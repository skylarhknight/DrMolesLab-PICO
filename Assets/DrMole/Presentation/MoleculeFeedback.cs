using UnityEngine;
using UnityEngine.Rendering;

namespace DrMole.Presentation
{
    // Workspace-owned presentation only. The caller plays success feedback after a committed edit.
    // Geometry uses the existing shipped shaders, so the same effects work on both XR targets.
    public sealed class MoleculeFeedback : MonoBehaviour
    {
        public const float FormDuration = 0.24f;
        const float PopDuration = 0.32f;
        const int DashCount = 10;
        const int RingSegments = 48;
        const int VoiceCount = 4;
        readonly Transform[] _dashes = new Transform[DashCount];
        readonly Burst[] _bursts = new Burst[VoiceCount];
        Material _ghost, _held, _red;
        AudioClip _joinSound, _breakSound;
        Transform _ghostRoot;
        int _nextVoice;

        public Material StretchedMaterial => _red;

        // The authored village cues (LabAudioAssets) when present, otherwise the procedural tones owned here.
        public AudioClip JoinSound => Authored(SoundCue.Join) ?? _joinSound;
        public AudioClip BreakSound => Authored(SoundCue.Break) ?? _breakSound;

        static AudioClip Authored(SoundCue cue)
        {
            var clip = LabAudioAssets.Loaded != null ? LabAudioAssets.Loaded.Cue(cue) : null;
            return clip != null ? clip : null;
        }

        sealed class Burst
        {
            public Transform Root, Left, Right;
            public readonly Transform[] Sparks = new Transform[6];
            public AudioSource Audio;
            public Vector3 A, B;
            public float Started;
            public bool Breaking, Active;
        }

        public static MoleculeFeedback Create(Transform parent, LabTheme theme)
        {
            var feedback = Shapes.Empty("Molecule Feedback", parent).AddComponent<MoleculeFeedback>();
            // Copies are owned here, never changes to the shared theme or atom colors.
            feedback._ghost = Tint(theme.ghostBond, "Bond preview cyan", new Color(0.35f, 0.95f, 1f, 0.7f));
            feedback._held = Tint(theme.tether, "Held atom mint", new Color(0.1f, 1f, 0.64f));
            feedback._red = Tint(theme.Connection, "Stretched bond red", new Color(1f, 0.08f, 0.12f));
            feedback._ghostRoot = Shapes.Empty("Dashed join preview", feedback.transform).transform;
            for (int i = 0; i < DashCount; i++)
                feedback._dashes[i] = feedback.Cylinder("Dash " + i, feedback._ghostRoot, feedback._ghost);
            feedback.HideJoin();
            feedback._joinSound = MakeSound("Bond forming", false);
            feedback._breakSound = MakeSound("Bond pop", true);
            for (int i = 0; i < VoiceCount; i++) feedback._bursts[i] = feedback.CreateBurst(i);
            return feedback;
        }

        static Material Tint(Material source, string name, Color color)
        {
            var mat = new Material(source) { name = name };
            if (mat.HasProperty("_BaseColor")) mat.SetColor("_BaseColor", color);
            if (mat.HasProperty("_Color")) mat.SetColor("_Color", color);
            return mat;
        }

        Transform Cylinder(string name, Transform parent, Material material)
        {
            var go = Shapes.Primitive(PrimitiveType.Cylinder, name, parent, Vector3.zero, Vector3.one, material);
            var renderer = go.GetComponent<Renderer>();
            renderer.shadowCastingMode = ShadowCastingMode.Off;
            renderer.receiveShadows = false;
            return go.transform;
        }

        public void ShowJoin(Vector3 a, Vector3 b, float radiusA = 0, float radiusB = 0)
        {
            var axis = b - a;
            float distance = axis.magnitude;
            if (distance <= radiusA + radiusB + 0.002f) { HideJoin(); return; }
            a += axis / distance * radiusA;
            b -= axis / distance * radiusB;
            _ghostRoot.gameObject.SetActive(true);
            // Real gaps, not transparency sorting or a screen-space shader: visible in both eyes.
            for (int i = 0; i < DashCount; i++)
            {
                float start = (i + 0.12f) / DashCount;
                float end = (i + 0.72f) / DashCount;
                Shapes.Span(_dashes[i], Vector3.Lerp(a, b, start), Vector3.Lerp(a, b, end), 0.0012f);
            }
        }

        public void HideJoin()
        {
            if (_ghostRoot != null) _ghostRoot.gameObject.SetActive(false);
        }

        public LineRenderer CreateHeldIndicator(Transform model)
        {
            var ring = Shapes.Empty("Held molecule indicator", model).AddComponent<LineRenderer>();
            ring.sharedMaterial = _held;
            ring.useWorldSpace = true;
            ring.loop = true;
            ring.positionCount = RingSegments;
            ring.widthMultiplier = 0.0013f;
            ring.numCornerVertices = 2;
            ring.shadowCastingMode = ShadowCastingMode.Off;
            ring.receiveShadows = false;
            ring.enabled = false;
            return ring;
        }

        public void ShowHeld(ModelView model, bool selected, Transform viewer, AtomView pulled = null)
        {
            var atom = model.HeldAtom != null ? model.HeldAtom : model.Atoms[0];
            if (model.Docked && pulled != null) atom = pulled;
            PlaceIndicator(model.HeldIndicator, atom, selected, viewer);
            if (model.PullIndicator != null)
                PlaceIndicator(model.PullIndicator, pulled, selected && pulled != null && pulled != atom, viewer);
        }

        static void PlaceIndicator(LineRenderer ring, AtomView atom, bool selected, Transform viewer)
        {
            ring.enabled = selected && viewer != null && atom != null;
            if (!ring.enabled) return;
            var center = atom.transform.position;
            float radius = LabMetrics.AtomRadius(atom.Element) + 0.004f;
            // Tight ring at the pinch target, just outside the sphere silhouette.
            var toViewer = viewer.position - center;
            var facing = toViewer.sqrMagnitude > 1e-8f ? Quaternion.LookRotation(toViewer, viewer.up) : viewer.rotation;
            for (int i = 0; i < RingSegments; i++)
            {
                float angle = i * (Mathf.PI * 2f / RingSegments);
                ring.SetPosition(i, center + facing * new Vector3(Mathf.Cos(angle), Mathf.Sin(angle), 0) * radius);
            }
        }

        Burst CreateBurst(int index)
        {
            var root = Shapes.Empty("Bond effect " + index, transform).transform;
            var burst = new Burst { Root = root };
            burst.Left = Cylinder("Connector left", root, _red);
            burst.Right = Cylinder("Connector right", root, _red);
            for (int i = 0; i < burst.Sparks.Length; i++)
                burst.Sparks[i] = Cylinder("Accent " + i, root, _held);
            burst.Audio = root.gameObject.AddComponent<AudioSource>();
            burst.Audio.playOnAwake = false;
            burst.Audio.spatialBlend = 1f;
            burst.Audio.dopplerLevel = 0f;
            burst.Audio.rolloffMode = AudioRolloffMode.Linear;
            burst.Audio.minDistance = 0.2f;
            burst.Audio.maxDistance = 2f;
            burst.Audio.volume = SoundLevel;
            root.gameObject.SetActive(false);
            return burst;
        }

        const float SoundLevel = 0.16f;

        public void PlayJoin(Vector3 a, Vector3 b) => Play(a, b, false);
        public void PlayBreak(Vector3 a, Vector3 b) => Play(a, b, true);

        void Play(Vector3 a, Vector3 b, bool breaking)
        {
            // Bounded geometry and audio voices, including rapid repeated edits.
            var burst = _bursts[_nextVoice++ % VoiceCount];
            burst.Audio.Stop();
            burst.A = transform.InverseTransformPoint(a);
            burst.B = transform.InverseTransformPoint(b);
            burst.Started = Time.unscaledTime;
            burst.Breaking = breaking;
            burst.Active = true;
            burst.Root.position = (a + b) * 0.5f;
            burst.Root.gameObject.SetActive(true);
            burst.Left.gameObject.SetActive(breaking);
            burst.Right.gameObject.SetActive(breaking);
            Animate(burst, 0);
            burst.Audio.clip = breaking ? BreakSound : JoinSound;
            burst.Audio.pitch = 1f + ((_nextVoice * 37) % 9 - 4) * .01f;
            burst.Audio.volume = SoundLevel * LabAudio.Effects;
            burst.Audio.Play();
        }

        void Update()
        {
            foreach (var burst in _bursts)
            {
                if (burst == null || !burst.Active) continue;
                float t = (Time.unscaledTime - burst.Started) / PopDuration;
                if (t >= 1f)
                {
                    burst.Active = false;
                    burst.Root.gameObject.SetActive(false);
                }
                else Animate(burst, t);
            }
        }

        void Animate(Burst burst, float t)
        {
            var a = transform.TransformPoint(burst.A);
            var b = transform.TransformPoint(burst.B);
            var mid = (a + b) * 0.5f;
            var axis = b - a;
            var rotation = axis.sqrMagnitude > 1e-8f ? Quaternion.LookRotation(axis.normalized) : Quaternion.identity;
            float ease = 1f - (1f - t) * (1f - t);
            float shrink = 1f - ease;
            burst.Root.position = mid;
            if (burst.Breaking)
            {
                // Two actual connector halves recoil from the split and shrink away.
                Shapes.Span(burst.Left, a, Vector3.Lerp(mid, a, ease), LabMetrics.BondRadius * shrink);
                Shapes.Span(burst.Right, b, Vector3.Lerp(mid, b, ease), LabMetrics.BondRadius * shrink);
            }
            for (int i = 0; i < burst.Sparks.Length; i++)
            {
                // Spread accents over a sphere so the pop never collapses to a line from the side.
                float z = 1f - 2f * (i + 0.5f) / burst.Sparks.Length;
                float radial = Mathf.Sqrt(1f - z * z);
                float angle = i * 2.399963f;
                var direction = rotation * new Vector3(radial * Mathf.Cos(angle), radial * Mathf.Sin(angle), z);
                float radius = burst.Breaking ? Mathf.Lerp(0.004f, 0.032f, ease) : Mathf.Lerp(0.025f, 0.003f, ease);
                var center = mid + direction * radius;
                Shapes.Span(burst.Sparks[i], center, center + direction * 0.009f * shrink, 0.0018f * shrink);
            }
        }

        public void Clear()
        {
            HideJoin();
            foreach (var burst in _bursts)
            {
                if (burst == null) continue;
                burst.Active = false;
                burst.Audio.Stop();
                burst.Root.gameObject.SetActive(false);
            }
        }

        void OnDisable() => Clear();
        void OnApplicationFocus(bool focused) { if (!focused) Clear(); }
        void OnApplicationPause(bool paused) { if (paused) Clear(); }

        void OnDestroy()
        {
            Destroy(_ghost);
            Destroy(_held);
            Destroy(_red);
            Destroy(_joinSound);
            Destroy(_breakSound);
        }

        // Short, softly enveloped procedural UI sounds: no imported assets or runtime downloads.
        static AudioClip MakeSound(string name, bool breaking)
        {
            const int rate = 24000;
            float duration = breaking ? 0.095f : 0.14f;
            var samples = new float[Mathf.CeilToInt(rate * duration)];
            float phase = 0;
            for (int i = 0; i < samples.Length; i++)
            {
                float t = (float)i / rate;
                float u = (float)i / (samples.Length - 1);
                float frequency = breaking ? Mathf.Lerp(600f, 160f, u) : Mathf.Lerp(440f, 740f, u);
                phase += 2f * Mathf.PI * frequency / rate;
                float envelope = Mathf.Min(t / 0.006f, 1f) * Mathf.Pow(1f - u, 2f);
                samples[i] = (Mathf.Sin(phase) + 0.18f * Mathf.Sin(phase * 2f)) * envelope * 0.45f;
            }
            var clip = AudioClip.Create(name, samples.Length, 1, rate, false);
            clip.SetData(samples, 0);
            return clip;
        }
    }
}
