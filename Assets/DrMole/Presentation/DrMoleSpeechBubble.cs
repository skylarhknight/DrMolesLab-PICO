using System;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace DrMole.Presentation
{
    // A world-space, solid speech bubble. Only its presentation turns toward the viewer;
    // the character/tool pose and application guidance remain independently owned.
    public sealed class DrMoleSpeechBubble : MonoBehaviour
    {
        public const int PuffCount = 12;
        public const float PuffSeconds = .7f;
        // Base sizes before the text and caption size settings.
        public const float TitleSize = .135f, CaptionSize = .145f, StatusSize = .11f;
        // Small round close control in the bubble's top-right corner.
        public const float CloseSize = .03f;
        const float BaseWidth = .54f;
        static readonly Color Ink = new Color(.16f, .19f, .18f);
        LabContext _ctx;
        Transform _viewer, _face, _shell, _tail, _smoke;
        TextMeshPro _title, _badge;
        AudioSource _voice;
        PokeButton _readAll;
        string _glyphs, _spokenLanguage;
        int _shown;
        float _glyphDelay, _syllableDelay;
        // Babble intonation: a gentle per-word pitch walk (deterministic per line).
        float _wordPitch = 1f;
        System.Random _intonation;
        bool _quiet, _suspended;
        readonly Transform[] _puffs = new Transform[PuffCount];
        readonly Vector3[] _origins = new Vector3[PuffCount];
        readonly Vector3[] _drift = new Vector3[PuffCount];
        Material _paper, _puffMaterial;
        Mesh _shellMesh, _tailMesh, _puffMesh;
        string _lastCaption, _lastStatus, _lastLanguage;
        float _textScale, _captionScale, _puffTime = PuffSeconds;
        bool _layoutDirty = true, _focused = true, _paused;
        int _spaceRevision;
        Vector2 _size;

        public TextMeshPro Caption { get; private set; }
        public TextMeshPro Status { get; private set; }
        public PokeButton CloseButton { get; private set; }
        public PokeButton TalkButton { get; private set; }
        public Transform Face => _face;
        public bool IsOpen { get; private set; } = true;
        public bool IsDispersing => _puffTime < PuffSeconds;
        public bool IsSpeaking { get; private set; }
        public Vector2 Size => _size;
        public event Action<bool> VisibilityChanged;
        // Localized, visible speech on start; null on completion or interruption.
        public event Action<string> SpeechChanged;

        public static DrMoleSpeechBubble Create(LabContext ctx, Transform parent, string badge)
        {
            var bubble = parent.gameObject.AddComponent<DrMoleSpeechBubble>();
            bubble._ctx = ctx;
            bubble._spaceRevision = ctx.Gate.SpaceRevision;
            bubble._viewer = Camera.main != null ? Camera.main.transform : null;
            bubble._face = Shapes.Empty("Face", parent, new Vector3(0, .15f, -.025f)).transform;
            bubble._paper = new Material(ctx.Theme.enamel) { name = "Dr Mole • warm porcelain speech" };
            bubble._paper.color = new Color(.97f, .94f, .84f);
            if (bubble._paper.HasProperty("_Smoothness")) bubble._paper.SetFloat("_Smoothness", .12f);
            bubble._puffMaterial = new Material(bubble._paper) { name = "Dr Mole • smoke puffs" };
            bubble._shellMesh = RoundedVolume();
            bubble._tailMesh = TailVolume();
            bubble._puffMesh = PuffMesh();
            bubble._shell = bubble.MeshObject("Speech volume", bubble._face, bubble._shellMesh, bubble._paper);
            bubble._tail = bubble.MeshObject("Speech tail", bubble._face, bubble._tailMesh, bubble._paper);
            bubble._title = Shapes.Label("Title", bubble._face, Vector3.zero, "<b>Dr. Mole</b>", TitleSize, .32f, TextAlignmentOptions.TopLeft);
            bubble.Caption = Shapes.Caption("Caption", bubble._face, Vector3.zero, "", CaptionSize, .5f);
            bubble.Status = Shapes.Caption("Status", bubble._face, Vector3.zero, "", StatusSize, .5f);
            bubble._badge = Shapes.Label("Badge", bubble._face, Vector3.zero, badge, .055f, .40f, TextAlignmentOptions.BottomLeft);
            var speechFont = LabText.SpeechFont;
            foreach (var text in new[] { bubble._title, bubble.Caption, bubble.Status, bubble._badge })
            {
                text.color = Ink;
                text.overflowMode = TextOverflowModes.Overflow;
                if (speechFont != null && text != bubble._badge) text.font = speechFont;
            }
            bubble.Caption.alignment = bubble.Status.alignment = TextAlignmentOptions.TopLeft;
            // Only a development build with unverified content shows a badge.
            bubble._badge.gameObject.SetActive(!string.IsNullOrEmpty(badge));
            bubble.CloseButton = PokeButton.CreatePlate("Speech Close", bubble._face, Vector3.zero, new Vector2(CloseSize, CloseSize),
                "<b>X</b>", ctx.Theme, ctx.Theme.button, ctx.Theme.hover, Color.white, cornerFraction: .5f);
            bubble.CloseButton.Pressed += bubble.Close;
            bubble._readAll = PokeButton.Create("Read whole caption", bubble._face, Vector3.zero, new Vector2(.085f, .034f), "Read all", ctx.Theme);
            bubble._readAll.Pressed += bubble.FinishSpeech;
            bubble._readAll.gameObject.SetActive(false);
            bubble.TalkButton = PokeButton.Create("Talk to Dr. Mole", parent, new Vector3(0, -.22f, -.19f), new Vector2(.12f, .04f), "Talk", ctx.Theme);
            bubble.TalkButton.Pressed += bubble.Open;
            bubble.TalkButton.gameObject.SetActive(false);
            bubble._smoke = Shapes.Empty("Speech smoke", parent).transform;
            var props = new MaterialPropertyBlock();
            var palette = new[] { new Color(.85f, .82f, .74f), new Color(.77f, .84f, .80f), new Color(.82f, .78f, .86f) };
            for (int i = 0; i < PuffCount; i++)
            {
                var puff = bubble.MeshObject("Smoke puff " + i, bubble._smoke, bubble._puffMesh, bubble._puffMaterial);
                props.SetColor("_BaseColor", palette[i % palette.Length]);
                puff.GetComponent<Renderer>().SetPropertyBlock(props);
                puff.gameObject.SetActive(false);
                bubble._puffs[i] = puff;
            }
            bubble._voice = parent.gameObject.AddComponent<AudioSource>();
            bubble._voice.playOnAwake = false;
            bubble._voice.spatialBlend = 1f;
            bubble._voice.dopplerLevel = 0f;
            bubble._voice.rolloffMode = AudioRolloffMode.Linear;
            bubble._voice.minDistance = .45f;
            bubble._voice.maxDistance = 4f;
            ctx.Tracking.TrackingLost += bubble.Interrupt;
            bubble.RefreshLayout();
            return bubble;
        }

        Transform MeshObject(string name, Transform parent, Mesh mesh, Material material)
        {
            var go = Shapes.Empty(name, parent);
            go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var renderer = go.AddComponent<MeshRenderer>();
            renderer.sharedMaterial = material;
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return go.transform;
        }

        public void SetCaption(string text, bool reopen = false)
        {
            text ??= "";
            if (Caption.text != text)
            {
                FinishSpeech();
                Caption.text = text;
                _layoutDirty = true;
                if (_quiet) UpdateQuietBubble();
            }
            if (reopen) Open();
        }

        // Put the full English source into TMP once. Translation, rich text and wrapping
        // still see an entire sentence while maxVisibleCharacters exposes its rendered glyphs.
        public void Speak(string text)
        {
            SetQuiet(false);
            SetCaption(text, reopen: true);
            FinishSpeech();
            if (string.IsNullOrEmpty(text) || LabMotion.Reduced || !_focused || _paused || _suspended) return;
            _glyphs = null;
            _shown = 0;
            _glyphDelay = _syllableDelay = 0f;
            _wordPitch = 1f;
            _intonation = new System.Random(text.GetHashCode());
            _spokenLanguage = LabText.Current;
            IsSpeaking = true;
            LabAudio.Speaking = true;
            Caption.maxVisibleCharacters = 0;
            _readAll.gameObject.SetActive(true);
        }

        public void FinishSpeech()
        {
            bool wasSpeaking = IsSpeaking;
            IsSpeaking = false;
            LabAudio.Speaking = false;
            if (_voice != null) _voice.Stop();
            if (Caption != null) Caption.maxVisibleCharacters = int.MaxValue;
            if (_readAll != null) _readAll.gameObject.SetActive(false);
            if (wasSpeaking) SpeechChanged?.Invoke(null);
        }

        // Quiet labs still surface recovery notices and explicitly requested experiments.
        public void SetQuiet(bool quiet)
        {
            if (_quiet == quiet) return;
            _quiet = quiet;
            FinishSpeech();
            if (quiet)
            {
                Caption.text = "";
                _layoutDirty = true;
                UpdateQuietBubble();
                if (Status.text.Length != 0) Open();
            }
            else
            {
                _title.text = "<b>Dr. Mole</b>";
                TalkButton.Text = "Talk";
            }
        }

        void UpdateQuietBubble()
        {
            string label = Caption.text.Length != 0 ? "Experiment" : "Lab status";
            _title.text = "<b>" + label + "</b>";
            TalkButton.Text = label;
            if (Caption.text.Length != 0 || Status.text.Length != 0) return;
            // A bubble closed with X (which can end the tutorial) still finishes its smoke puff.
            IsOpen = false;
            _face.gameObject.SetActive(false);
            TalkButton.gameObject.SetActive(false);
        }

        public void SetStatus(string text)
        {
            text ??= "";
            if (Status.text == text) return;
            Status.text = text;
            _layoutDirty = true;
            // A new recovery/error notice must not disappear behind a previously dismissed tip.
            if (!string.IsNullOrEmpty(text)) Open();
            else if (_quiet) UpdateQuietBubble();
        }

        public void Open()
        {
            if (_quiet && Caption.text.Length == 0 && Status.text.Length == 0) return;
            CancelSmoke();
            IsOpen = true;
            _face.gameObject.SetActive(true);
            TalkButton.gameObject.SetActive(false);
            _layoutDirty = true;
            VisibilityChanged?.Invoke(true);
        }

        public void Close()
        {
            if (!IsOpen) return;
            FinishSpeech();
            IsOpen = false;
            _face.gameObject.SetActive(false);
            TalkButton.gameObject.SetActive(true);
            if (!LabMotion.Reduced && _focused && !_paused && gameObject.activeInHierarchy)
            {
                _smoke.SetPositionAndRotation(_face.position, _face.rotation);
                _puffTime = 0;
                for (int i = 0; i < PuffCount; i++)
                {
                    float angle = i * Mathf.PI * 2f / PuffCount;
                    _origins[i] = new Vector3(Mathf.Cos(angle) * _size.x * .32f, Mathf.Sin(angle) * _size.y * .30f, -.015f);
                    _drift[i] = new Vector3(Mathf.Cos(angle) * .12f, Mathf.Sin(angle) * .07f + .065f, -.025f - .01f * (i % 3));
                    _puffs[i].gameObject.SetActive(true);
                    _puffs[i].localRotation = Quaternion.Euler(i * 29, i * 47, i * 13);
                }
                Advance(0);
            }
            VisibilityChanged?.Invoke(false);
        }

        // Fixed-size reused puff set; callers/tests may advance the cosmetic clock explicitly.
        public void Advance(float seconds)
        {
            if (IsSpeaking) AdvanceSpeech(Mathf.Max(0f, seconds));
            if (!IsDispersing) return;
            if (LabMotion.Reduced || !_focused || _paused) { CancelSmoke(); return; }
            _puffTime += Mathf.Max(0, seconds);
            float t = Mathf.Clamp01(_puffTime / PuffSeconds);
            for (int i = 0; i < PuffCount; i++)
            {
                _puffs[i].localPosition = _origins[i] + _drift[i] * Mathf.SmoothStep(0, 1, t);
                float swell = Mathf.Lerp(.65f, 1.15f, Mathf.Clamp01(t * 4)) * (1 - Mathf.SmoothStep(.22f, 1, t));
                float size = (.037f + (i % 4) * .007f) * swell;
                _puffs[i].localScale = new Vector3(size, size * (1 + .13f * (i % 2)), size);
            }
            if (t >= 1) CancelSmoke();
        }

        void AdvanceSpeech(float seconds)
        {
            if (LabMotion.Reduced || !_focused || _paused || _spokenLanguage != LabText.Current)
            {
                FinishSpeech();
                return;
            }
            if (_glyphs == null)
            {
                Caption.ForceMeshUpdate();
                _glyphs = Caption.GetParsedText();
                SpeechChanged?.Invoke(_glyphs);
            }
            _glyphDelay -= seconds;
            _syllableDelay -= seconds;
            while (_shown < _glyphs.Length && _glyphDelay <= 0f)
            {
                char glyph = _glyphs[_shown++];
                Caption.maxVisibleCharacters = _shown;
                if (char.IsWhiteSpace(glyph) && _intonation != null)
                    _wordPitch = Mathf.Clamp(_wordPitch + ((float)_intonation.NextDouble() - .5f) * .1f, .92f, 1.1f);
                if (char.IsLetterOrDigit(glyph) && _syllableDelay <= 0f)
                {
                    if (LabAudio.Voice > 0f && AudioListener.volume > 0f)
                    {
                        // Original babble: one short blip per letter, its vowel color taken from the letter.
                        _voice.clip = LabAudio.MoleBlip(LabAudio.BabbleVowel(glyph), glyph + _shown);
                        _voice.pitch = _wordPitch * Intonation(_shown - 1);
                        _voice.volume = .25f * LabAudio.Voice;
                        _voice.Play();
                    }
                    // CJK characters are each a syllable; Latin letters blip about every other letter.
                    _syllableDelay = glyph >= 0x2E80 ? 0f : .05f; // CJK radicals and beyond
                }
                bool punctuation = char.IsPunctuation(glyph) && glyph != '\'' && glyph != '’' && glyph != '-';
                _glyphDelay += punctuation || glyph == '\n' ? .14f : char.IsWhiteSpace(glyph) ? .018f : .027f;
            }
            if (_shown >= _glyphs.Length) FinishSpeech();
        }

        // Questions rise over their last few letters; exclamations sit a little higher.
        float Intonation(int index)
        {
            for (int i = index; i < _glyphs.Length; i++)
            {
                char c = _glyphs[i];
                if (c == '?' || c == '？') return 1f + .2f * Mathf.Clamp01(1f - (i - index) / 10f);
                if (c == '!' || c == '！') return 1.06f;
                if (c == '.' || c == '。' || c == '\n') return 1f;
            }
            return 1f;
        }

        void Update()
        {
            if (_ctx == null) return;
            if (_spaceRevision != _ctx.Gate.SpaceRevision) { _spaceRevision = _ctx.Gate.SpaceRevision; Interrupt(); }
            Advance(Time.unscaledDeltaTime);
            if (_layoutDirty || _textScale != Shapes.TextScale || _captionScale != Shapes.CaptionScale
                || _lastCaption != Caption.text || _lastStatus != Status.text || _lastLanguage != LabText.Current) RefreshLayout();
        }

        void LateUpdate()
        {
            if (_viewer == null && Camera.main != null) _viewer = Camera.main.transform;
            if (_viewer == null) return;
            FaceViewer(_face);
            if (!IsOpen) FaceViewer(TalkButton.transform);
        }

        void FaceViewer(Transform face)
        {
            Vector3 away = face.position - _viewer.position;
            if (away.sqrMagnitude < .000001f) return;
            Vector3 up = Mathf.Abs(Vector3.Dot(away.normalized, Vector3.up)) > .98f ? _viewer.up : Vector3.up;
            face.rotation = Quaternion.LookRotation(away, up);
        }

        void RefreshLayout()
        {
            _textScale = Shapes.TextScale; _captionScale = Shapes.CaptionScale;
            _lastCaption = Caption.text; _lastStatus = Status.text; _lastLanguage = LabText.Current;
            // Grow the physical bubble with accessibility text; never shrink the requested font size.
            float width = BaseWidth * Mathf.Max(1, _textScale);
            float contentWidth = width - .05f;
            float captionHeight = Mathf.Max(.055f, LabText.PreferredSize(Caption, Caption.text, contentWidth, Mathf.Infinity).y);
            float statusHeight = string.IsNullOrEmpty(Status.text) ? 0 : LabText.PreferredSize(Status, Status.text, contentWidth, Mathf.Infinity).y + .012f;
            float height = Mathf.Max(.19f, captionHeight + statusHeight + .105f);
            _size = new Vector2(width, height);
            _shell.localScale = new Vector3(width, height, 1);
            _tail.localPosition = new Vector3(-width * .12f, -height / 2f + .008f, .004f);
            // Anchor the lower edge above Dr Mole rather than letting long captions cover his face.
            _face.localPosition = new Vector3(0, .035f + height / 2f, -.025f);
            float top = height / 2f;
            SetTextRect(_title, new Vector3(-width / 2f + .025f, top - .016f, -.019f), contentWidth - .15f, .034f);
            SetTextRect(Caption, new Vector3(-width / 2f + .025f, top - .060f, -.019f), contentWidth, captionHeight + .004f);
            SetTextRect(Status, new Vector3(-width / 2f + .025f, top - .068f - captionHeight, -.019f), contentWidth, Mathf.Max(.01f, statusHeight));
            SetTextRect(_badge, new Vector3(-width / 2f + .025f, -height / 2f + .040f, -.019f), contentWidth, .017f);
            CloseButton.transform.localPosition = new Vector3(width / 2f - .036f, top - .032f, -.016f);
            _readAll.transform.localPosition = new Vector3(width / 2f - .1f, top - .032f, -.022f);
            _layoutDirty = false;
        }

        static void SetTextRect(TextMeshPro text, Vector3 at, float width, float height)
        {
            text.rectTransform.pivot = new Vector2(0, 1);
            text.rectTransform.sizeDelta = new Vector2(width, height);
            text.transform.localPosition = at;
        }

        void CancelSmoke()
        {
            _puffTime = PuffSeconds;
            foreach (var puff in _puffs) if (puff != null) puff.gameObject.SetActive(false);
        }
        void Interrupt()
        {
            CancelSmoke();
            FinishSpeech();
        }
        public void SetSuspended(bool suspended)
        {
            _suspended = suspended;
            if (suspended) Interrupt();
        }
        void OnDisable() => Interrupt();
        void OnApplicationFocus(bool focus) { _focused = focus; if (!focus) Interrupt(); }
        void OnApplicationPause(bool pause) { _paused = pause; if (pause) Interrupt(); }
        void OnDestroy()
        {
            if (_ctx != null) _ctx.Tracking.TrackingLost -= Interrupt;
            foreach (var asset in new UnityEngine.Object[] { _paper, _puffMaterial, _shellMesh, _tailMesh, _puffMesh })
                if (asset != null) Destroy(asset);
        }

        static Mesh RoundedVolume()
        {
            const int steps = 5, count = steps * 4;
            var points = new Vector2[count];
            for (int corner = 0; corner < 4; corner++)
            {
                float a0 = corner * Mathf.PI / 2;
                Vector2 center = new Vector2(corner == 0 || corner == 3 ? .39f : -.39f, corner < 2 ? .28f : -.28f);
                for (int s = 0; s < steps; s++)
                {
                    float a = a0 + s * Mathf.PI / (2 * (steps - 1));
                    points[corner * steps + s] = center + new Vector2(Mathf.Cos(a) * .11f, Mathf.Sin(a) * .22f);
                }
            }
            var verts = new List<Vector3>(); var triangles = new List<int>();
            foreach (var p in points) verts.Add(new Vector3(p.x * .97f, p.y * .94f, -.014f));
            foreach (var p in points) verts.Add(new Vector3(p.x, p.y, -.006f));
            foreach (var p in points) verts.Add(new Vector3(p.x, p.y, .009f));
            verts.Add(new Vector3(0, 0, -.014f)); verts.Add(new Vector3(0, 0, .009f));
            for (int i = 0; i < count; i++)
            {
                int n = (i + 1) % count;
                triangles.AddRange(new[] { count * 3, n, i, count * 3 + 1, count * 2 + i, count * 2 + n });
                for (int ring = 0; ring < 2; ring++)
                {
                    int a = ring * count + i, b = ring * count + n, c = (ring + 1) * count + i, d = (ring + 1) * count + n;
                    triangles.AddRange(new[] { a, b, c, b, d, c });
                }
            }
            return FlatMesh("Faceted speech bubble", verts, triangles);
        }

        static Mesh TailVolume()
        {
            var v = new List<Vector3> { new Vector3(-.035f, 0, -.011f), new Vector3(.025f, 0, -.011f), new Vector3(.018f, -.043f, -.006f),
                new Vector3(-.035f, 0, .012f), new Vector3(.025f, 0, .012f), new Vector3(.018f, -.043f, .007f) };
            return FlatMesh("Speech tail", v, new List<int> { 0,1,2, 5,4,3, 0,3,4, 0,4,1, 1,4,5, 1,5,2, 2,5,3, 2,3,0 });
        }

        static Mesh PuffMesh()
        {
            float t = (1 + Mathf.Sqrt(5)) / 2;
            var v = new List<Vector3> { new Vector3(-1,t,0), new Vector3(1,t,0), new Vector3(-1,-t,0), new Vector3(1,-t,0),
                new Vector3(0,-1,t),new Vector3(0,1,t),new Vector3(0,-1,-t),new Vector3(0,1,-t),
                new Vector3(t,0,-1),new Vector3(t,0,1),new Vector3(-t,0,-1),new Vector3(-t,0,1) };
            for (int i = 0; i < v.Count; i++) v[i] = v[i].normalized * .5f;
            return FlatMesh("Faceted smoke", v, new List<int> {0,11,5,0,5,1,0,1,7,0,7,10,0,10,11,1,5,9,5,11,4,11,10,2,10,7,6,7,1,8,3,9,4,3,4,2,3,2,6,3,6,8,3,8,9,4,9,5,2,4,11,6,2,10,8,6,7,9,8,1});
        }
        static Mesh FlatMesh(string name, List<Vector3> vertices, List<int> indices)
        {
            var v = new Vector3[indices.Count]; var tris = new int[indices.Count];
            for (int i = 0; i < v.Length; i++) { v[i] = vertices[indices[i]]; tris[i] = i; }
            var mesh = new Mesh { name = name, vertices = v, triangles = tris };
            mesh.RecalculateNormals(); mesh.RecalculateBounds(); return mesh;
        }
    }
}
