using System.Collections.Generic;
using TMPro;
using UnityEngine;

namespace DrMole.Presentation
{
    // F03/F15 inspection scale: an enlarged, view-only copy of one workspace model, floating in front of the user and
    // turning with the real model. The real model keeps its size, so joins, detach, the cradle and the geometry solver
    // never see a scaled model, and two-hand detach is never overloaded with scaling. A small Magnify button appears
    // above a held model (poke it with the other hand, or point and pull the trigger); the copy has -, + and Close.
    // The copy mirrors the model's visible meshes every frame (atoms, bonds, stereo marks, electron clouds); text
    // and line indicators stay on the real model.
    public sealed class ModelMagnifier : MonoBehaviour
    {
        public const float MinScale = 2f;
        public const float MaxScale = 4f;
        public const float ScaleStep = 1f;
        // The copy never grows past this radius (meters), so a large model is enlarged less or not offered at all.
        public const float MaxRadius = 0.25f;
        // Up and to the right of the default layout (guide panel ahead, tools below the chest), so it covers none of them.
        const float ViewDistance = 0.5f;
        const float ViewSide = 0.4f;
        const float ViewRise = 0.05f;
        const float ButtonGap = 0.06f;

        sealed class Part
        {
            public Renderer Source;
            public Transform Copy;
            public Renderer CopyRenderer;
        }

        LabContext _ctx;
        PokeButton _open;
        Transform _view;
        Transform _controls;
        TextMeshPro _scaleLabel;
        readonly List<Part> _parts = new List<Part>();
        readonly List<Renderer> _scan = new List<Renderer>();
        ModelView _source;
        string _sourceAtom;
        ModelView _offered;
        float _scale = 3f;
        Vector3 _anchor;
        // Measured when the copy opens or is rebuilt, so idle atom motion never makes the copy pulse.
        float _radius;

        public bool IsOpen => _source != null;
        public ModelView Source => _source;
        // The requested level (2x-4x); Applied is what the radius cap allows for this model.
        public float Scale => _scale;
        public float Applied { get; private set; }
        public int PartCount => _parts.Count;
        public bool Offered => _open.gameObject.activeSelf;
        public Transform View => _view;

        public static ModelMagnifier Create(LabContext ctx, Transform parent)
        {
            var go = Shapes.Empty("Model Magnifier", parent);
            var magnifier = go.AddComponent<ModelMagnifier>();
            magnifier._ctx = ctx;
            magnifier._open = PokeButton.Create("Magnify Model", go.transform, Vector3.zero, new Vector2(0.075f, 0.03f), "Magnify", ctx.Theme);
            magnifier._open.Pressed += () => magnifier.Open(magnifier._offered);
            magnifier._open.gameObject.SetActive(false);

            magnifier._view = Shapes.Empty("Magnified Copy", go.transform).transform;
            magnifier._controls = Shapes.Empty("Magnifier Controls", go.transform).transform;
            var smaller = PokeButton.Create("Magnifier Smaller", magnifier._controls, new Vector3(-0.08f, 0, 0), new Vector2(0.035f, 0.03f), "-", ctx.Theme);
            smaller.Pressed += () => magnifier.SetScale(magnifier._scale - ScaleStep);
            magnifier._scaleLabel = Shapes.Label("Scale", magnifier._controls, new Vector3(-0.035f, 0, 0), "", 0.1f, 0.05f);
            var larger = PokeButton.Create("Magnifier Larger", magnifier._controls, new Vector3(0.01f, 0, 0), new Vector2(0.035f, 0.03f), "+", ctx.Theme);
            larger.Pressed += () => magnifier.SetScale(magnifier._scale + ScaleStep);
            var close = PokeButton.Create("Magnifier Close", magnifier._controls, new Vector3(0.075f, 0, 0), new Vector2(0.07f, 0.03f), "Close", ctx.Theme);
            close.Pressed += magnifier.Close;
            magnifier._controls.gameObject.SetActive(false);
            return magnifier;
        }

        // Radius of the model around its centroid, atoms included (meters).
        public static float Radius(ModelView model)
        {
            var center = model.Centroid();
            float radius = 0f;
            foreach (var atom in model.Atoms)
                radius = Mathf.Max(radius, (atom.transform.position - center).magnitude + LabMetrics.AtomRadius(atom.Element));
            return radius;
        }

        // The largest enlargement this model may get, never above the requested level.
        public static float AllowedScale(float requested, float radius) =>
            radius <= 1e-5f ? requested : Mathf.Min(requested, MaxRadius / radius);

        public static bool Worthwhile(ModelView model) =>
            model != null && model.Atoms.Count > 0 && AllowedScale(MaxScale, Radius(model)) >= MinScale;

        public void Open(ModelView model)
        {
            if (model == null || model.Atoms.Count == 0) return;
            Close();
            _source = model;
            _sourceAtom = model.Atoms[0].AtomId;
            var head = Camera.main != null ? Camera.main.transform : null;
            var forward = head != null ? Vector3.ProjectOnPlane(head.forward, Vector3.up) : Vector3.forward;
            if (forward.sqrMagnitude < 1e-4f) forward = Vector3.forward;
            forward.Normalize();
            var eye = head != null ? head.position : model.Centroid();
            var right = Vector3.Cross(Vector3.up, forward);
            _anchor = eye + forward * ViewDistance + right * ViewSide + Vector3.up * ViewRise;
            var facing = Vector3.ProjectOnPlane(_anchor - eye, Vector3.up);
            _controls.rotation = Quaternion.LookRotation(facing.sqrMagnitude > 1e-6f ? facing.normalized : forward, Vector3.up);
            _controls.gameObject.SetActive(true);
            Rebuild();
            Sync();
            LabAudio.Play(SoundCue.Press, _anchor);
        }

        public void Close()
        {
            foreach (var part in _parts) if (part.Copy != null) Destroy(part.Copy.gameObject);
            _parts.Clear();
            _source = null;
            _sourceAtom = null;
            if (_controls != null) _controls.gameObject.SetActive(false);
        }

        public void SetScale(float scale)
        {
            _scale = Mathf.Clamp(Mathf.Round(scale / ScaleStep) * ScaleStep, MinScale, MaxScale);
            if (IsOpen) Sync();
        }

        void LateUpdate()
        {
            OfferButton();
            if (_source == null && _sourceAtom != null) Reattach();
            if (_source == null) return;
            if (NeedsRebuild()) Rebuild();
            Sync();
        }

        // Shown above the held model when it is worth enlarging and not already shown.
        void OfferButton()
        {
            var held = _ctx.Workspace != null ? _ctx.Workspace.HeldModel : null;
            bool show = held != null && held != _source && Worthwhile(held);
            _offered = show ? held : null;
            if (_open.gameObject.activeSelf != show) _open.gameObject.SetActive(show);
            if (!show) return;
            float top = float.MinValue;
            foreach (var atom in held.Atoms) top = Mathf.Max(top, atom.transform.position.y + LabMetrics.AtomRadius(atom.Element));
            var center = held.Centroid();
            var position = new Vector3(center.x, top + ButtonGap, center.z);
            var head = Camera.main != null ? Camera.main.transform.position : position - Vector3.forward;
            var away = Vector3.ProjectOnPlane(position - head, Vector3.up);
            _open.transform.SetPositionAndRotation(position, away.sqrMagnitude > 1e-8f ? Quaternion.LookRotation(away, Vector3.up) : Quaternion.identity);
        }

        // Any edit rebuilds the model views; the copy follows the model that now holds the same first atom.
        void Reattach()
        {
            if (_ctx.Workspace != null)
                foreach (var model in _ctx.Workspace.Models)
                    if (model != null && model.Contains(_sourceAtom))
                    {
                        _source = model;
                        Rebuild();
                        return;
                    }
            Close();
        }

        void Scan(List<Renderer> into)
        {
            into.Clear();
            foreach (var r in _source.GetComponentsInChildren<Renderer>(true))
                if (r is MeshRenderer && r.GetComponent<TMP_Text>() == null && r.GetComponent<MeshFilter>() != null) into.Add(r);
        }

        bool NeedsRebuild()
        {
            Scan(_scan);
            if (_scan.Count != _parts.Count) return true;
            for (int i = 0; i < _scan.Count; i++) if (_parts[i].Source != _scan[i]) return true;
            return false;
        }

        void Rebuild()
        {
            foreach (var part in _parts) if (part.Copy != null) Destroy(part.Copy.gameObject);
            _parts.Clear();
            Scan(_scan);
            _radius = Radius(_source);
            foreach (var source in _scan)
            {
                var go = new GameObject("Copy " + source.name);
                go.transform.SetParent(_view, false);
                go.AddComponent<MeshFilter>().sharedMesh = source.GetComponent<MeshFilter>().sharedMesh;
                var renderer = go.AddComponent<MeshRenderer>();
                renderer.sharedMaterials = source.sharedMaterials;
                renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                _parts.Add(new Part { Source = source, Copy = go.transform, CopyRenderer = renderer });
            }
        }

        // The copy sits at the anchor, centered on the model's centroid, turned like the model and scaled up.
        void Sync()
        {
            if (_source == null) return;
            var model = _source.transform;
            var center = _source.Centroid();
            Applied = AllowedScale(_scale, _radius);
            _view.SetPositionAndRotation(_anchor, model.rotation);
            _view.localScale = Vector3.one * Applied;
            var inverse = Quaternion.Inverse(model.rotation);
            foreach (var part in _parts)
            {
                if (part.Source == null) continue;
                var t = part.Source.transform;
                part.Copy.localPosition = inverse * (t.position - center);
                part.Copy.localRotation = inverse * t.rotation;
                part.Copy.localScale = t.lossyScale;
                part.CopyRenderer.enabled = part.Source.enabled && part.Source.gameObject.activeInHierarchy;
                if (part.CopyRenderer.sharedMaterial != part.Source.sharedMaterial) part.CopyRenderer.sharedMaterials = part.Source.sharedMaterials;
            }
            _controls.position = _anchor + Vector3.down * (_radius * Applied + 0.04f);
            _scaleLabel.text = $"{Applied:0.#}x";
        }

        void OnDisable() => Close();
    }
}
