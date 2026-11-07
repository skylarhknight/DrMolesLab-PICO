using UnityEngine;

namespace DrMole.Presentation
{
    // Cosmetic presentation only. None of these methods select, delete, or modify a lab object.
    // Icon is an unanimated wrapper around the imported model; shell/pop transforms are siblings.
    [DisallowMultipleComponent]
    public sealed class BubbleVisual : MonoBehaviour
    {
        public enum VisualState { Idle, Hover, Ready, Cancel, Dispose, Pop, Hidden }

        [SerializeField] Transform _icon;
        [SerializeField] Animation _iconAnimation;
        [SerializeField] Renderer _shell;
        [SerializeField] Transform _shellTransform;
        [SerializeField] Transform _popRoot;
        [SerializeField] AudioSource _audio;
        [SerializeField] AudioClip _popSound;
        [SerializeField] AudioClip _swooshSound;
        [SerializeField] Transform _previewItem;
        [SerializeField] Transform _disposalTarget;

        static readonly int TintId = Shader.PropertyToID("_Tint");
        static readonly int GlowId = Shader.PropertyToID("_Glow");
        static readonly int OpacityId = Shader.PropertyToID("_Opacity");
        static readonly int SurfaceTimeId = Shader.PropertyToID("_SurfaceTime");
        static readonly Color Pearl = new Color(0.76f, 0.92f, 1f, 1f);
        static readonly Color Teal = new Color(0.12f, 0.92f, 0.80f, 1f);
        static readonly Color Red = new Color(1f, 0.23f, 0.29f, 1f);
        const float IntakeSeconds = 0.45f;
        const float CloseSeconds = 0.30f;
        const float PopSeconds = 0.30f;
        const float DisposalIntakeFraction = 0.48f;
        const float PulseRadiansPerSecond = 2f * Mathf.PI * 0.8f;

        MaterialPropertyBlock _properties;
        AnimationState _clip;
        Transform[] _droplets;
        Vector3[] _dropletPositions;
        Vector3[] _dropletScales;
        Vector3 _iconScale, _shellScale, _previewPosition, _previewScale;
        float _stateTime, _hoverSeconds, _surfaceTime, _scale = 1f, _glow, _cancelStart;
        Color _tint = Pearl;
        VisualState _state;
        bool _captured, _hovered;
        bool _runtimePresentation;
        Transform _disposalCopy;
        Vector3 _copyPosition, _copyScale;

        public VisualState State => _state;
        public float StateTime => _stateTime;
        public float HoverSeconds => _hoverSeconds;
        public bool IsPopped => _state == VisualState.Hidden;
        public float DisposalProgress => _state == VisualState.Dispose
            ? Mathf.Clamp01(_stateTime / (Reduced ? 0.05f : IntakeSeconds)) : 0f;
        // Preview galleries may request reduced motion without changing the user's saved setting.
        public bool ReducedMotionOverride { get; set; }
        bool Reduced => ReducedMotionOverride || LabMotion.Reduced;

        public void Configure(Transform icon, Animation iconAnimation, Renderer shell,
            Transform shellTransform, Transform popRoot, AudioSource audio, AudioClip popSound,
            AudioClip swooshSound, Transform previewItem = null, Transform disposalTarget = null)
        {
            if (_captured) ResetVisuals();
            _icon = icon;
            _iconAnimation = iconAnimation;
            _shell = shell;
            _shellTransform = shellTransform;
            _popRoot = popRoot;
            _audio = audio;
            _popSound = popSound;
            _swooshSound = swooshSound;
            _previewItem = previewItem;
            _disposalTarget = disposalTarget;
            Capture();
            PreviewIdle();
        }

        void Awake() => Capture();
        void OnEnable() => PreviewIdle();
        void OnDisable()
        {
            if (!_captured) return;
            PreviewIdle();
            if (_iconAnimation != null) _iconAnimation.Stop();
        }

        void Capture()
        {
            _properties = _properties ?? new MaterialPropertyBlock();
            _iconScale = _icon != null ? _icon.localScale : Vector3.one;
            _shellScale = _shellTransform != null ? _shellTransform.localScale : Vector3.one;
            var shellMesh = _shell != null ? _shell.GetComponent<MeshFilter>() : null;
            if (shellMesh != null && shellMesh.sharedMesh != null)
            {
                // Start from the source bounds so repeated configuration cannot accumulate padding.
                var bounds = shellMesh.sharedMesh.bounds;
                bounds.extents *= 1.04f;
                _shell.localBounds = bounds;
            }
            if (_previewItem != null)
            {
                _previewPosition = _previewItem.localPosition;
                _previewScale = _previewItem.localScale;
            }
            int count = _popRoot != null ? _popRoot.childCount : 0;
            _droplets = new Transform[count];
            _dropletPositions = new Vector3[count];
            _dropletScales = new Vector3[count];
            for (int i = 0; i < count; i++)
            {
                _droplets[i] = _popRoot.GetChild(i);
                _dropletPositions[i] = _droplets[i].localPosition;
                _dropletScales[i] = _droplets[i].localScale;
            }
            if (_iconAnimation != null)
            {
                _iconAnimation.playAutomatically = false;
                _iconAnimation.cullingType = AnimationCullingType.AlwaysAnimate;
                _iconAnimation.Stop();
            }
            if (_audio != null) _audio.ignoreListenerVolume = false;
            _captured = true;
        }

        public void PreviewIdle()
        {
            if (!_captured) Capture();
            ResetVisuals();
            SetState(VisualState.Idle, "Idle");
            SampleClip(0f);
        }

        public void SetHovered(bool hovered)
        {
            if (!_captured) Capture();
            if (_hovered == hovered) return;
            _hovered = hovered;
            _hoverSeconds = 0f;
            if (_state != VisualState.Idle && _state != VisualState.Hover) return;
            SetState(hovered ? VisualState.Hover : VisualState.Idle, hovered ? "Hover" : "Idle");
            Render(0f);
        }

        public void SetTrashReady(bool ready)
        {
            if (!_captured) Capture();
            if (_state == VisualState.Dispose || _state == VisualState.Pop || _state == VisualState.Hidden) return;
            if (ready)
            {
                if (_state == VisualState.Ready) return;
                SetState(VisualState.Ready, "Ready");
            }
            else
            {
                if (_state != VisualState.Ready) return;
                float opened = Reduced ? 1f : _clip == null ? 1f : Mathf.Clamp01(_stateTime / Mathf.Max(0.001f, _clip.length));
                SetState(VisualState.Cancel, "Cancel");
                // A partial approach reverses from its current lid pose instead of snapping fully open.
                _cancelStart = _clip == null ? 0f : (1f - opened) * _clip.length;
            }
            Render(0f);
        }

        public void Pop()
        {
            if (!_captured) Capture();
            if (_state == VisualState.Pop || _state == VisualState.Hidden) return;
            BeginPop();
            Render(0f);
        }

        // Live presentation never displays the authored gallery dummy.
        public void UseRuntimePresentation()
        {
            _runtimePresentation = true;
            if (_previewItem != null) _previewItem.gameObject.SetActive(false);
        }

        // The caller owns this non-interactive mesh snapshot and must destroy it after the effect.
        // The application's deletion/stow command must already have succeeded before this is called.
        public void PlayDisposal(Transform cosmeticCopy)
        {
            if (_state == VisualState.Dispose || _state == VisualState.Pop || _state == VisualState.Hidden) return;
            _disposalCopy = cosmeticCopy;
            if (_disposalCopy != null)
            {
                _copyPosition = _disposalCopy.localPosition;
                _copyScale = _disposalCopy.localScale;
                _disposalCopy.gameObject.SetActive(true);
            }
            PlayDisposal();
        }

        // Without a supplied snapshot, the art gallery uses its authored dummy only.
        public void PlayDisposal()
        {
            if (!_captured) Capture();
            if (_state == VisualState.Dispose || _state == VisualState.Pop || _state == VisualState.Hidden) return;
            SetState(VisualState.Dispose, "Dispose");
            if (_previewItem != null && !_runtimePresentation)
            {
                _previewItem.localPosition = _previewPosition;
                _previewItem.localScale = _previewScale;
                _previewItem.gameObject.SetActive(true);
            }
            PlaySound(_swooshSound);
            Render(0f);
        }

        void Update() => Advance(Time.unscaledDeltaTime);

        // The gallery and validation can advance an exact time without entering Play Mode.
        public void Advance(float seconds)
        {
            if (float.IsNaN(seconds) || float.IsInfinity(seconds) || seconds < 0f) return;
            if (!_captured) Capture();
            if (_state == VisualState.Hidden) return;
            // A separate clock prevents a surface jump when hover/trash states change. Freezing it
            // preserves the current shape when reduced motion is enabled, rather than snapping to rest.
            if (!Reduced) _surfaceTime += seconds;
            _stateTime += seconds;
            if (_hovered && (_state == VisualState.Hover || _state == VisualState.Ready)) _hoverSeconds += seconds;
            float disposeSeconds = Reduced ? 0.10f : IntakeSeconds + CloseSeconds;
            if (_state == VisualState.Dispose && _stateTime >= disposeSeconds)
            {
                float remainder = _stateTime - disposeSeconds;
                BeginPop();
                _stateTime = remainder;
            }
            if (_state == VisualState.Pop && _stateTime >= (Reduced ? 0.05f : PopSeconds))
            {
                SetState(VisualState.Hidden, null);
                SetVisible(false);
                if (_popRoot != null) _popRoot.gameObject.SetActive(false);
                return;
            }
            float cancelSeconds = Reduced ? 0.05f : _clip != null ? Mathf.Max(0f, _clip.length - _cancelStart) : CloseSeconds;
            if (_state == VisualState.Cancel && _stateTime >= cancelSeconds)
                SetState(_hovered ? VisualState.Hover : VisualState.Idle, _hovered ? "Hover" : "Idle");
            Render(seconds);
        }

        void Render(float dt)
        {
            bool ready = _state == VisualState.Ready || _state == VisualState.Dispose;
            bool hover = _state == VisualState.Hover;
            float pulse = !Reduced && (hover || ready) ? Mathf.Sin(_stateTime * PulseRadiansPerSecond) : 0f;
            float targetScale = ready ? 1.14f : hover ? 1.10f : 1f;
            float blend = Reduced ? 1f : 1f - Mathf.Exp(-dt * 16f);
            _scale = Mathf.Lerp(_scale, targetScale, blend);
            _tint = Color.Lerp(_tint, ready ? Red : hover ? Teal : Pearl, blend);
            _glow = Mathf.Lerp(_glow, ready ? 0.55f : hover ? 0.42f : 0.08f, blend);
            float scale = _scale + pulse * 0.012f;
            float opacity = 0.82f;
            if (_state == VisualState.Pop)
            {
                float t = Mathf.Clamp01(_stateTime / (Reduced ? 0.05f : PopSeconds));
                scale *= 1f + 0.12f * t;
                opacity *= 1f - Mathf.SmoothStep(0f, 1f, Mathf.Clamp01(t * 3f));
                if (_icon != null) _icon.localScale = _iconScale * scale * Mathf.Max(0f, 1f - t * 5f);
                RenderPop(t);
            }
            else if (_icon != null) _icon.localScale = _iconScale * scale;
            if (_shellTransform != null) _shellTransform.localScale = _shellScale * scale;
            ApplyFilm(_tint, _glow + pulse * 0.05f, opacity);

            if (_state == VisualState.Dispose)
            {
                float intake = Reduced ? 0.05f : IntakeSeconds;
                float close = Reduced ? 0.05f : CloseSeconds;
                // Sample first so the intake endpoint follows this frame's fitted, animated can.
                // The authored clip holds its lid open for 48%; its remaining frames close it.
                float fraction = _stateTime < intake ? (_stateTime / intake) * DisposalIntakeFraction
                    : DisposalIntakeFraction + Mathf.Clamp01((_stateTime - intake) / close) * (1f - DisposalIntakeFraction);
                SampleClip(_clip != null ? fraction * _clip.length : 0f);
                float t = Mathf.Clamp01(_stateTime / intake);
                var item = _disposalCopy != null ? _disposalCopy : _runtimePresentation ? null : _previewItem;
                if (item != null)
                {
                    Vector3 target = _disposalTarget != null ? _disposalTarget.position
                        : _icon != null ? _icon.TransformPoint(Vector3.up * 0.10f) : transform.position;
                    if (item.parent != null) target = item.parent.InverseTransformPoint(target);
                    float eased = t * t * (3f - 2f * t);
                    item.localPosition = Vector3.Lerp(_disposalCopy != null ? _copyPosition : _previewPosition, target, eased);
                    item.localScale = (_disposalCopy != null ? _copyScale : _previewScale) * (1f - eased);
                    item.gameObject.SetActive(t < 1f);
                }
            }
            else if (_state == VisualState.Idle) SampleClip(Reduced ? 0f : LoopTime(_stateTime));
            else if (_state == VisualState.Hover)
                SampleClip(Reduced && _clip != null ? _clip.length * 0.5f : LoopTime(_stateTime));
            else if (_state == VisualState.Ready)
                SampleClip(Reduced && _clip != null ? _clip.length : _stateTime);
            else if (_state == VisualState.Cancel)
                SampleClip(Reduced && _clip != null ? _clip.length : _cancelStart + _stateTime);
            else if (_state == VisualState.Pop) SampleClip(Reduced && _clip != null ? _clip.length : _stateTime);
        }

        void SetState(VisualState state, string clipName)
        {
            if (_clip != null) _clip.enabled = false;
            _state = state;
            _stateTime = 0f;
            _cancelStart = 0f;
            _clip = _iconAnimation != null && clipName != null ? _iconAnimation[clipName] : null;
            if (_clip == null) return;
            _clip.wrapMode = WrapMode.ClampForever;
            _clip.speed = 0f;
            _clip.weight = 1f;
        }

        float LoopTime(float time) => _clip != null && _clip.length > 0f ? Mathf.Repeat(time, _clip.length) : 0f;

        void SampleClip(float time)
        {
            if (_clip == null || _iconAnimation == null) return;
            _clip.time = Mathf.Clamp(time, 0f, _clip.length);
            _clip.enabled = true;
            _iconAnimation.Sample();
        }

        void BeginPop()
        {
            SetState(VisualState.Pop, "Activate");
            if (_previewItem != null) _previewItem.gameObject.SetActive(false);
            if (_disposalCopy != null) _disposalCopy.gameObject.SetActive(false);
            if (_popRoot != null) _popRoot.gameObject.SetActive(!Reduced);
            PlaySound(_popSound);
        }

        void RenderPop(float t)
        {
            float spread = 1f + 1.1f * (1f - (1f - t) * (1f - t));
            for (int i = 0; i < _droplets.Length; i++)
            {
                _droplets[i].localPosition = _dropletPositions[i] * spread - Vector3.up * (0.16f * t * t);
                _droplets[i].localScale = _dropletScales[i] * (1f - t);
            }
        }

        void ApplyFilm(Color tint, float glow, float opacity)
        {
            if (_shell == null) return;
            _shell.GetPropertyBlock(_properties);
            _properties.SetColor(TintId, tint);
            _properties.SetFloat(GlowId, Mathf.Max(0f, glow));
            _properties.SetFloat(OpacityId, opacity);
            _properties.SetFloat(SurfaceTimeId, _surfaceTime);
            _shell.SetPropertyBlock(_properties);
        }

        void SetVisible(bool visible)
        {
            if (_shell != null) _shell.enabled = visible;
            if (_icon != null) _icon.gameObject.SetActive(visible);
        }

        void ResetVisuals()
        {
            if (_disposalCopy != null) _disposalCopy.gameObject.SetActive(false);
            _disposalCopy = null;
            _hovered = false;
            _hoverSeconds = 0f;
            _stateTime = 0f;
            _surfaceTime = 0f;
            _state = VisualState.Idle;
            _scale = 1f;
            _tint = Pearl;
            _glow = 0.08f;
            if (_audio != null) _audio.Stop();
            SetVisible(true);
            if (_icon != null) _icon.localScale = _iconScale;
            if (_shellTransform != null) _shellTransform.localScale = _shellScale;
            if (_previewItem != null)
            {
                _previewItem.localPosition = _previewPosition;
                _previewItem.localScale = _previewScale;
                _previewItem.gameObject.SetActive(false);
            }
            if (_popRoot != null) _popRoot.gameObject.SetActive(false);
            RenderPop(0f);
            ApplyFilm(Pearl, 0.08f, 0.82f);
        }

        void PlaySound(AudioClip clip)
        {
            if (clip != null && _audio != null && _audio.isActiveAndEnabled && UnityEngine.Application.isPlaying)
                _audio.PlayOneShot(clip, LabAudio.Effects);
        }
    }
}
