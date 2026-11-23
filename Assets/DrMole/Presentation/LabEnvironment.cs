using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace DrMole.Presentation
{
    // Cosmetic surroundings only. Application code retains chemistry, modes and placement ownership.
    public sealed class LabEnvironment : MonoBehaviour
    {
        public const float RoomHalfWidth = 3.2f, WallHeight = 3f;
        public const int DustParticleLimit = 24;
        public static readonly Color Background = new Color(.60f, .69f, .75f, 1f);

        [Serializable] public sealed class ProbeBinding
        {
            public Renderer renderer;
            public float[] coefficients;
        }
        [Serializable] public sealed class BakedLighting
        {
            public Texture2D[] colors = Array.Empty<Texture2D>();
            public Texture2D[] directions = Array.Empty<Texture2D>();
            public MeshRenderer[] renderers = Array.Empty<MeshRenderer>();
            public int[] indices = Array.Empty<int>();
            public Vector4[] scaleOffsets = Array.Empty<Vector4>();
            public ProbeBinding[] probes = Array.Empty<ProbeBinding>();
        }
        [Serializable] public sealed class Researcher
        {
            public Animation animation;
            public Renderer renderer;
            public ResearcherStationProps station;
            public string rareClipName;
        }

        [SerializeField] BakedLighting lighting = new BakedLighting();
        [SerializeField] Researcher[] researchers = Array.Empty<Researcher>();
        [SerializeField] ParticleSystem[] dust = Array.Empty<ParticleSystem>();
        [SerializeField] Transform benchSurround;
        [SerializeField] Transform floatingWorktop;
        [SerializeField] string[] sourceIds = Array.Empty<string>();
        [SerializeField] int authoredPlacements;
        LightmapData[] _previousMaps, _installedMaps;
        LightmapsMode _previousMapMode, _installedMapMode;
        Light[] _otherDirectionals;
        bool[] _directionalsEnabled;
        ResearcherPerformance[] _performances;
        System.Random _activityRandom;
        float _rareDelay;
        int _pendingEvent = -1;
        int _lastEvent = -1;
        BenchController _bench;
        bool _installed, _reduced, _suspended, _focused = true, _applicationPaused, _motionStopped;
        static readonly int RoomMatrix = Shader.PropertyToID("_LaboratoryWorldToLocal");

        public int AuthoredPlacementCount => authoredPlacements;
        public int SourceFamilyCount => sourceIds.Length;
        public int BakedMapCount => lighting.colors.Length;
        public int ResearcherCount => researchers.Length;
        public bool HasResearcherPerformances()
        {
            int rareStations = 0;
            foreach (var actor in researchers)
            {
                if (actor == null || actor.animation == null || actor.renderer == null || actor.station == null || !actor.station.HasBindings
                    || actor.animation.GetClip("WorkingRest") == null) return false;
                bool hasEvent = !string.IsNullOrEmpty(actor.rareClipName);
                if (actor.animation.GetClipCount() != (hasEvent ? 6 : 5)) return false;
                if (hasEvent)
                {
                    if (actor.animation.GetClip(actor.rareClipName) == null) return false;
                    rareStations++;
                }
            }
            return researchers.Length == 3 && rareStations == 2;
        }
        public bool AmbientMotionStopped => !isActiveAndEnabled || _motionStopped;
        public Transform BenchSurround => benchSurround;
        public Transform FloatingWorktop => floatingWorktop;

        public static LabEnvironment Create(LabTheme theme, Transform trackingSpace)
        {
            // MR-only sessions do not need any laboratory meshes, animation clips or lightmaps.
            var go = new GameObject("Virtual Lab");
            go.SetActive(false);
            go.transform.SetParent(trackingSpace, false);
            return go.AddComponent<LabEnvironment>();
        }

        public bool TryPrepareRoom(out string problem)
        {
            problem = null;
            if (BakedMapCount > 0) return true;
            var prefab = Resources.Load<GameObject>("VRLaboratoryRoom");
            var template = prefab == null ? null : prefab.GetComponent<LabEnvironment>();
            if (template == null || prefab.activeSelf || template.floatingWorktop == null || template.BakedMapCount == 0 || template.SourceFamilyCount != 49 || !template.HasResearcherPerformances())
            {
                problem = "Missing or incomplete baked VRLaboratoryRoom prefab. Run the laboratory import and lighting bake before packaging.";
                return false;
            }
            var content = Instantiate(prefab, transform, false);
            var authored = content.GetComponent<LabEnvironment>();
            Configure(authored.lighting, authored.researchers, authored.dust, authored.benchSurround,
                authored.sourceIds, authored.authoredPlacements, authored.floatingWorktop);
            // The stable host owns mode events. Only this instance's child bindings are transferred.
            authored.enabled = false;
            Destroy(authored);
            content.name = "Authored Room";
            content.SetActive(true);
            return true;
        }

        // Editor authoring contract; bindings refer to this prefab's children and persistent lightmap assets.
        public void Configure(BakedLighting baked, Researcher[] cast, ParticleSystem[] particles,
            Transform surround, string[] families, int placements, Transform worktop)
        {
            lighting = baked ?? throw new ArgumentNullException(nameof(baked));
            researchers = cast ?? Array.Empty<Researcher>();
            dust = particles ?? Array.Empty<ParticleSystem>();
            benchSurround = surround;
            floatingWorktop = worktop;
            sourceIds = families ?? Array.Empty<string>();
            authoredPlacements = placements;
        }

        public void FollowBench(BenchController bench) => _bench = bench;

        public void SetBakedLighting(BakedLighting baked) => lighting = baked ?? throw new ArgumentNullException(nameof(baked));

        // Explicit entry/recovery boundary, never continuous head following or work-height following.
        public void AlignToWorkspace(Transform workspace)
        {
            if (workspace == null) return;
            var forward = Vector3.ProjectOnPlane(workspace.forward, Vector3.up).normalized;
            if (forward.sqrMagnitude < .5f) forward = Vector3.forward;
            var position = workspace.position - forward * .5f;
            if (transform.parent != null)
            {
                var local = transform.parent.InverseTransformPoint(position);
                local.y = 0f;
                position = transform.parent.TransformPoint(local);
            }
            else position.y = 0f;
            transform.SetPositionAndRotation(position, Quaternion.LookRotation(forward, Vector3.up));
            if (isActiveAndEnabled) Shader.SetGlobalMatrix(RoomMatrix, transform.worldToLocalMatrix);
            ResetAmbientPose();
        }

        public void SetAmbientPaused(bool paused) { _suspended = paused; RefreshMotionState(); }

        void OnEnable()
        {
            if (!UnityEngine.Application.isPlaying) return;
            InstallLighting();
            if (_bench != null && floatingWorktop != null)
            {
                _bench.UseRoomWorktop(true);
                SyncWorkbench();
            }
            InitializeResearchers();
            Shader.SetGlobalMatrix(RoomMatrix, transform.worldToLocalMatrix);
            _reduced = LabMotion.Reduced;
            _motionStopped = !ShouldAnimate;
            ResetAmbientPose();
            SetDustPlaying(ShouldAnimate);
        }

        void OnDisable()
        {
            if (!UnityEngine.Application.isPlaying && !_installed) return;
            if (_bench != null && floatingWorktop != null) _bench.UseRoomWorktop(false);
            ResetAmbientPose();
            SetDustPlaying(false);
            RestoreLighting();
        }

        bool ShouldAnimate => !_suspended && _focused && !_applicationPaused && !LabMotion.Reduced;

        void InitializeResearchers()
        {
            if (_performances != null) return;
            _activityRandom = new System.Random(Guid.NewGuid().GetHashCode());
            _performances = new ResearcherPerformance[researchers.Length];
            for (int i = 0; i < researchers.Length; i++)
                _performances[i] = new ResearcherPerformance(researchers[i], new System.Random(_activityRandom.Next()));
        }

        void ResetAmbientPose()
        {
            if (_performances == null) return;
            foreach (var performance in _performances) performance.Reset();
            _pendingEvent = -1;
            _rareDelay = NextEventDelay();
        }

        float NextEventDelay() => 75f + (float)_activityRandom.NextDouble() * 75f;

        void RefreshMotionState()
        {
            bool stopped = !ShouldAnimate;
            if (_motionStopped == stopped && _reduced == LabMotion.Reduced) return;
            _motionStopped = stopped;
            _reduced = LabMotion.Reduced;
            ResetAmbientPose();
            SetDustPlaying(!stopped && isActiveAndEnabled);
        }

        void Update()
        {
            RefreshMotionState();
            TickResearchers(Mathf.Min(Time.unscaledDeltaTime, .1f), true);
            TickChirps(Time.unscaledDeltaTime);
        }

        // F14: now and then one of the critters in view gives a small chirp from where it stands (ambience only;
        // nothing depends on hearing it). Paused with the app and silent when no critter is visible.
        float _chirpDelay = 12f;
        void TickChirps(float deltaTime)
        {
            if (_applicationPaused || !_focused || researchers.Length == 0) return;
            _chirpDelay -= deltaTime;
            if (_chirpDelay > 0f) return;
            _chirpDelay = 20f + UnityEngine.Random.value * 20f;
            int first = UnityEngine.Random.Range(0, researchers.Length);
            for (int n = 0; n < researchers.Length; n++)
            {
                var renderer = researchers[(first + n) % researchers.Length].renderer;
                if (renderer == null || !renderer.isVisible) continue;
                LabAudio.Play(SoundCue.Critter, renderer.bounds.center);
                return;
            }
        }

        void TickResearchers(float deltaTime, bool visibleOnly)
        {
            if (_motionStopped || _performances == null || deltaTime <= 0f) return;
            _rareDelay -= deltaTime;
            if (_rareDelay <= 0f && (_pendingEvent < 0 || (visibleOnly && !researchers[_pendingEvent].renderer.isVisible)))
                _pendingEvent = ChooseEventStation(visibleOnly);

            for (int i = 0; i < _performances.Length; i++)
            {
                bool visible = !visibleOnly || researchers[i].renderer.isVisible;
                if (_performances[i].Tick(deltaTime, visible, i == _pendingEvent))
                {
                    _lastEvent = i;
                    _pendingEvent = -1;
                    _rareDelay = NextEventDelay();
                }
            }
        }

        int ChooseEventStation(bool visibleOnly)
        {
            // Prefer a different experiment when both event stations are in view.
            int first = _activityRandom.Next(_performances.Length);
            int fallback = -1;
            for (int n = 0; n < _performances.Length; n++)
            {
                int i = (first + n) % _performances.Length;
                if (!_performances[i].HasRareClip || (visibleOnly && !researchers[i].renderer.isVisible)) continue;
                if (i != _lastEvent) return i;
                fallback = i;
            }
            return fallback;
        }

        void LateUpdate() => SyncWorkbench();

        void SyncWorkbench()
        {
            bool digital = _bench != null && _bench.ShowsDigitalSurface;
            FollowWorkSurface(floatingWorktop, digital);
            var local = digital ? transform.InverseTransformPoint(_bench.transform.position) : Vector3.zero;
            FollowWorkSurface(benchSurround, digital && Mathf.Abs(local.x) < 2.25f && Mathf.Abs(local.z) < 2.25f
                && local.y > .35f && local.y < 1.65f);
        }

        void FollowWorkSurface(Transform visual, bool visible)
        {
            if (visual == null) return;
            if (visual.gameObject.activeSelf != visible) visual.gameObject.SetActive(visible);
            if (visible) visual.SetPositionAndRotation(_bench.transform.position, _bench.transform.rotation);
        }

        void OnApplicationFocus(bool focused) { _focused = focused; RefreshMotionState(); }
        void OnApplicationPause(bool paused) { _applicationPaused = paused; RefreshMotionState(); }

        void SetDustPlaying(bool playing)
        {
            foreach (var particles in dust)
            {
                if (particles == null) continue;
                if (playing) particles.Play(false);
                else particles.Stop(false, ParticleSystemStopBehavior.StopEmittingAndClear);
            }
        }

        void InstallLighting()
        {
            if (_installed) return;
            if (lighting.colors.Length == 0 || lighting.renderers.Length != lighting.indices.Length
                || lighting.indices.Length != lighting.scaleOffsets.Length)
                throw new InvalidOperationException("VR laboratory has incomplete baked lighting bindings.");
            _previousMaps = LightmapSettings.lightmaps;
            _previousMapMode = LightmapSettings.lightmapsMode;
            int offset = _previousMaps.Length;
            _installedMaps = new LightmapData[offset + lighting.colors.Length];
            Array.Copy(_previousMaps, _installedMaps, offset);
            for (int i = 0; i < lighting.colors.Length; i++)
                _installedMaps[offset + i] = new LightmapData
                {
                    lightmapColor = lighting.colors[i],
                    lightmapDir = i < lighting.directions.Length ? lighting.directions[i] : null
                };
            LightmapSettings.lightmaps = _installedMaps;
            _installedMapMode = lighting.directions.Length > 0 ? LightmapsMode.CombinedDirectional : LightmapsMode.NonDirectional;
            LightmapSettings.lightmapsMode = _installedMapMode;
            for (int i = 0; i < lighting.renderers.Length; i++)
            {
                if (lighting.renderers[i] == null) continue;
                lighting.renderers[i].lightmapIndex = offset + lighting.indices[i];
                lighting.renderers[i].lightmapScaleOffset = lighting.scaleOffsets[i];
            }
            foreach (var binding in lighting.probes)
            {
                if (binding.renderer == null || binding.coefficients == null || binding.coefficients.Length != 27) continue;
                var sh = new SphericalHarmonicsL2();
                for (int rgb = 0; rgb < 3; rgb++)
                    for (int coefficient = 0; coefficient < 9; coefficient++) sh[rgb, coefficient] = binding.coefficients[rgb * 9 + coefficient];
                var block = new MaterialPropertyBlock();
                binding.renderer.GetPropertyBlock(block);
                block.CopySHCoefficientArraysFrom(new[] { sh });
                binding.renderer.lightProbeUsage = LightProbeUsage.CustomProvided;
                binding.renderer.SetPropertyBlock(block);
            }
            _otherDirectionals = FindObjectsByType<Light>(FindObjectsSortMode.None);
            _directionalsEnabled = new bool[_otherDirectionals.Length];
            for (int i = 0; i < _otherDirectionals.Length; i++)
            {
                var light = _otherDirectionals[i];
                if (light.type != LightType.Directional || light.transform.IsChildOf(transform)) continue;
                _directionalsEnabled[i] = light.enabled;
                light.enabled = false;
            }
            _installed = true;
        }

        void RestoreLighting()
        {
            if (!_installed) return;
            var current = LightmapSettings.lightmaps;
            bool owns = current.Length == _installedMaps.Length && LightmapSettings.lightmapsMode == _installedMapMode;
            for (int i = 0; owns && i < current.Length; i++)
                owns = current[i].lightmapColor == _installedMaps[i].lightmapColor
                    && current[i].lightmapDir == _installedMaps[i].lightmapDir && current[i].shadowMask == _installedMaps[i].shadowMask;
            // Do not overwrite a later scene's replacement lighting.
            if (owns)
            {
                LightmapSettings.lightmaps = _previousMaps;
                LightmapSettings.lightmapsMode = _previousMapMode;
            }
            for (int i = 0; i < _otherDirectionals.Length; i++)
                if (_otherDirectionals[i] != null && _directionalsEnabled[i]) _otherDirectionals[i].enabled = true;
            _installed = false;
            _previousMaps = _installedMaps = null;
            _otherDirectionals = null;
            _directionalsEnabled = null;
        }
    }
}
