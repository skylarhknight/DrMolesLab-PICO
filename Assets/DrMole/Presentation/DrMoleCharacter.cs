using System;
using UnityEngine;

namespace DrMole.Presentation
{
    // F09/F13: authored whole-character performances, including chemistry props, stay on one
    // animation clock. This component only changes presentation; lab outcomes never depend on it.
    [DisallowMultipleComponent]
    public sealed class DrMoleCharacter : MonoBehaviour
    {
        const string Idle = "Idle";
        const string Talk = "Talk";
        const string Chemistry = "Chemistry";
        const float BlendSeconds = 0.3f;
        const float TrackingRecoverySeconds = 1.5f;
        static readonly string[] SmallIdles = { "Idle_PawDrum", "Idle_LookAround" };
        static readonly string[] RequiredClips = { Idle, "Idle_PawDrum", "Idle_LookAround", Chemistry };

        readonly System.Random _random = new System.Random();
        LabContext _ctx;
        Animation _animation;
        AnimationState _current, _previous;
        Transform _head, _viewer;
        float _currentTime, _previousTime, _blendTime, _idleRemaining, _recoveryRemaining;
        float _lookYaw, _lookPitch, _cameraSearchRemaining;
        int _lastSmall = -1, _smallSinceExperiment, _spaceRevision;
        bool _configured, _attention, _speaking, _focused = true, _paused, _suspended, _reduced;

        public string CurrentClip => _current != null ? _current.name : "";
        public float ClipTime => _currentTime;
        public bool IsPerforming => _current != null && CurrentClip != Idle;

        public static DrMoleCharacter Create(LabContext ctx, Transform parent)
        {
            var assets = DrMoleCharacterAssets.Load();
            var instance = assets.Create(parent);
            instance.name = "Dr. Mole";
            // Authored geometry faces +Z; tool and caption fronts face -Z in this project.
            instance.transform.localRotation = Quaternion.Euler(0f, 180f, 0f);
            var character = instance.AddComponent<DrMoleCharacter>();
            character.Configure(ctx, instance.GetComponent<Animation>(), assets.FindHead(instance));
            return character;
        }

        // Explicit references also let the asset preview and isolated tests use the same behavior.
        public void Configure(LabContext ctx, Animation animation, Transform head, Transform viewer = null)
        {
            if (animation == null) throw new ArgumentNullException(nameof(animation));
            if (head == null) throw new ArgumentNullException(nameof(head));
            if (!head.IsChildOf(animation.transform))
                throw new ArgumentException("Dr. Mole's head must belong to the animated hierarchy.", nameof(head));
            foreach (var name in RequiredClips)
                if (animation[name] == null || animation[name].length <= 0f)
                    throw new ArgumentException("Missing authored Dr. Mole clip: " + name, nameof(animation));

            Unsubscribe();
            if (_animation != null) _animation.Stop();
            _ctx = ctx;
            _animation = animation;
            _head = head;
            _viewer = viewer;
            _animation.playAutomatically = false;
            _animation.animatePhysics = false;
            _animation.cullingType = AnimationCullingType.AlwaysAnimate;
            _animation.Stop();
            foreach (AnimationState state in _animation)
            {
                state.speed = 0f;
                state.layer = 0;
                state.blendMode = AnimationBlendMode.Blend;
                state.wrapMode = WrapMode.ClampForever;
                state.enabled = false;
            }
            _configured = true;
            _spaceRevision = _ctx?.Gate?.SpaceRevision ?? 0;
            _reduced = LabMotion.Reduced;
            ResetToIdle();
            if (isActiveAndEnabled) Subscribe();
        }

        // Attention lasts only as long as the caller's fresh caption/status. Existing chemistry
        // is allowed to finish its pour, reaction, soot cleanup, and return to the resting pose.
        public void SetAttention(bool attentive) => _attention = attentive;

        // The speech bubble owns the localized reveal and syllable clock. Its completion,
        // Read all button, or interruption ends this loop while the caption stays readable.
        public void SpeakLine(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) { StopTalking(); return; }
            if (!_configured || !isActiveAndEnabled || !_focused || _paused || _suspended
                || LabMotion.Reduced || _recoveryRemaining > 0f) return;
            if (_animation[Talk] == null || _animation[Talk].length <= 0f) return;
            _speaking = true;
            if (CurrentClip == Idle || CurrentClip == SmallIdles[0] || CurrentClip == SmallIdles[1]) Begin(Talk);
        }

        public void StopTalking()
        {
            _speaking = false;
            if (_configured && CurrentClip == Talk) ReturnToIdle();
        }

        // The guide stays visible when the tabletop is suspended (for example, passthrough
        // unavailable). Keep the warning's companion calm until that application pause ends.
        // This is separate from OS pause/focus so resuming one cannot override the other.
        public void SetSuspended(bool suspended)
        {
            if (_suspended == suspended) return;
            _suspended = suspended;
            if (_configured) ResetToIdle();
        }

        public bool PlayGesture(string clipName)
        {
            if (!_configured || !isActiveAndEnabled || !_focused || _paused || _suspended || LabMotion.Reduced
                || _recoveryRemaining > 0f) return false;
            // Explicit actions can take over even on the first frame of a spoken line.
            if (_blendTime < BlendSeconds && CurrentClip != Talk && !(CurrentClip == Idle && _previous?.name == Talk)) return false;
            // These authored performances return to idle. DigDown/PopUp are paired asset clips,
            // not stand-alone guidance gestures: hiding the guide must not conceal its captions.
            if (clipName != "Wave" && clipName != "Approve" && clipName != "Disapprove"
                && clipName != "Hide_Peek" && clipName != Chemistry) return false;
            if (_animation[clipName] == null || _animation[clipName].length <= 0f) return false;
            if (CurrentClip == Chemistry || CurrentClip == clipName) return false;
            Begin(clipName);
            return true;
        }

        void OnEnable()
        {
            if (!_configured) return;
            Subscribe();
            ResetToIdle();
        }

        void OnDisable()
        {
            Unsubscribe();
            if (!_configured) return;
            ResetToIdle();
            _animation.Stop();
        }

        void Subscribe()
        {
            // Configure may run after OnEnable; remove first so repeated wiring is idempotent.
            if (_ctx?.Tracking == null) return;
            _ctx.Tracking.TrackingLost -= OnTrackingLost;
            _ctx.Tracking.TrackingLost += OnTrackingLost;
        }

        void Unsubscribe()
        {
            if (_ctx?.Tracking != null) _ctx.Tracking.TrackingLost -= OnTrackingLost;
        }

        void OnApplicationFocus(bool focused)
        {
            _focused = focused;
            if (!focused) OnTrackingLost();
        }

        void OnApplicationPause(bool paused)
        {
            _paused = paused;
            if (paused) OnTrackingLost();
        }

        void OnTrackingLost()
        {
            if (!_configured) return;
            ResetToIdle();
            _recoveryRemaining = TrackingRecoverySeconds;
        }

        // A scaled clock freezes with the lab. Limiting one frame's advance prevents a resume
        // hitch from jumping straight across a pour or a reaction; no elapsed-time catch-up.
        void LateUpdate() => Advance(Mathf.Min(Time.deltaTime, 0.1f));

        public void Advance(float seconds)
        {
            if (!_configured || !isActiveAndEnabled) return;
            if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds < 0f)
                throw new ArgumentOutOfRangeException(nameof(seconds));
            if (_spaceRevision != (_ctx?.Gate?.SpaceRevision ?? 0))
            {
                _spaceRevision = _ctx?.Gate?.SpaceRevision ?? 0;
                OnTrackingLost();
            }
            if (_reduced != LabMotion.Reduced)
            {
                _reduced = LabMotion.Reduced;
                ResetToIdle();
            }
            if (!_focused || _paused || _suspended || _reduced)
            {
                Sample();
                return;
            }

            _recoveryRemaining = Mathf.Max(0f, _recoveryRemaining - seconds);
            _currentTime += seconds;
            _previousTime += seconds;
            _blendTime += seconds;
            if (CurrentClip == Idle)
            {
                if (!_attention && _recoveryRemaining <= 0f)
                {
                    _idleRemaining -= seconds;
                    if (_idleRemaining <= 0f) BeginAmbient();
                }
            }
            else if (CurrentClip != Talk && _currentTime >= _current.length)
            {
                _currentTime = _current.length;
                if (_speaking) Begin(Talk);
                else ReturnToIdle();
            }

            Sample();
            FollowViewer(seconds);
        }

        void BeginAmbient()
        {
            // Two different small performances, then one complete experiment. Breathing gaps
            // are 6–10 seconds, so the four behaviors stay visible without back-to-back tricks.
            if (_smallSinceExperiment >= 2)
            {
                _smallSinceExperiment = 0;
                Begin(Chemistry);
                return;
            }
            _lastSmall = _lastSmall < 0 ? _random.Next(SmallIdles.Length) : 1 - _lastSmall;
            _smallSinceExperiment++;
            Begin(SmallIdles[_lastSmall]);
        }

        float NextIdleSeconds() => 6f + (float)_random.NextDouble() * 4f;

        void ReturnToIdle()
        {
            Begin(Idle);
            _idleRemaining = NextIdleSeconds();
        }

        void Begin(string name)
        {
            // Closing a line while Idle -> Talk is fading should reverse the same two
            // weights, not jump to a fully open jaw for the first frame of the fade out.
            if (_previous != null && _previous.name == name)
            {
                (_current, _previous) = (_previous, _current);
                (_currentTime, _previousTime) = (_previousTime, _currentTime);
                _blendTime = BlendSeconds - Mathf.Clamp(_blendTime, 0f, BlendSeconds);
                return;
            }
            if (_previous != null) _previous.enabled = false;
            _previous = _current;
            _previousTime = _currentTime;
            _current = _animation[name];
            _currentTime = 0f;
            _blendTime = 0f;
            _current.time = 0f;
            _current.weight = 0f;
            _current.enabled = true;
        }

        void ResetToIdle()
        {
            _animation.Stop();
            foreach (AnimationState state in _animation) state.enabled = false;
            _current = _animation[Idle];
            _previous = null;
            _currentTime = _previousTime = 0f;
            _speaking = false;
            _blendTime = BlendSeconds;
            _lookYaw = _lookPitch = 0f;
            _smallSinceExperiment = 0;
            _idleRemaining = NextIdleSeconds();
            Sample();
        }

        void Sample()
        {
            if (_current == null) return;
            float blend = Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(_blendTime / BlendSeconds));
            _current.time = ClipSampleTime(_current, _currentTime);
            _current.weight = _previous != null ? blend : 1f;
            _current.enabled = true;
            if (_previous != null)
            {
                _previous.time = ClipSampleTime(_previous, _previousTime);
                _previous.weight = 1f - blend;
                _previous.enabled = blend < 1f;
                if (blend >= 1f) _previous = null;
            }
            // Every authored clip keys hidden prop scales as well as bones. Sampling the whole
            // hierarchy restores flasks/stream/smoke/soot after cancellation, disable or a fade.
            _animation.Sample();
        }

        static float ClipSampleTime(AnimationState clip, float time) => clip.name == Idle || clip.name == Talk
            ? Mathf.Repeat(time, clip.length) : Mathf.Clamp(time, 0f, clip.length);

        void FollowViewer(float seconds)
        {
            if (_viewer == null)
            {
                _cameraSearchRemaining -= seconds;
                if (_cameraSearchRemaining <= 0f)
                {
                    var camera = Camera.main;
                    _viewer = camera != null ? camera.transform : null;
                    _cameraSearchRemaining = 1f;
                }
            }
            float yaw = 0f, pitch = 0f;
            bool canLook = _recoveryRemaining <= 0f && (CurrentClip == Idle || CurrentClip == Talk || CurrentClip == "Wave"
                || CurrentClip == "Approve" || CurrentClip == "Disapprove");
            if (canLook && _viewer != null)
            {
                var direction = _viewer.position - _head.position;
                if (direction.sqrMagnitude > 0.0225f && direction.sqrMagnitude < 12.25f)
                {
                    // Use the geometry's facing frame, not FBX bone local axes. This remains
                    // correct when a tool is carried, released facing its user, or mirrored.
                    var local = _animation.transform.InverseTransformDirection(direction);
                    float desiredYaw = Mathf.Atan2(local.x, local.z) * Mathf.Rad2Deg;
                    float desiredPitch = -Mathf.Atan2(local.y, new Vector2(local.x, local.z).magnitude) * Mathf.Rad2Deg;
                    if (Mathf.Abs(desiredYaw) < 65f && Mathf.Abs(desiredPitch) < 55f)
                    {
                        yaw = Mathf.Clamp(desiredYaw, -22f, 22f);
                        pitch = Mathf.Clamp(desiredPitch, -10f, 10f);
                    }
                }
            }
            float follow = 1f - Mathf.Exp(-4f * seconds);
            _lookYaw = Mathf.Lerp(_lookYaw, yaw, follow);
            _lookPitch = Mathf.Lerp(_lookPitch, pitch, follow);
            // Sample() has just restored the authored head pose, so this overlay cannot accrue
            // drift. It eases to zero for paw drumming, look-around and the chemistry narrative.
            _head.rotation = Quaternion.AngleAxis(_lookYaw, _animation.transform.up)
                * Quaternion.AngleAxis(_lookPitch, _animation.transform.right) * _head.rotation;
        }
    }
}
