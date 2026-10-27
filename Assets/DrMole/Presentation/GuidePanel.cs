using DrMole.Application;
using DrMole.Domain;
using TMPro;
using UnityEngine;

namespace DrMole.Presentation
{
    // F09 subset: short captions driven by GuideFlow, plus a truthful status line. Actions live in the HandMenu.
    public sealed class GuidePanel : MonoBehaviour
    {
        LabContext _ctx;
        TextMeshPro _caption;
        TextMeshPro _status;

        public static GuidePanel Create(LabContext ctx, Transform parent, string contentBadge)
        {
            var go = Shapes.Empty("Guide Panel", parent);
            var panel = go.AddComponent<GuidePanel>();
            panel._ctx = ctx;
            // The root stays upright (it is carried as a tool); the face leans back slightly.
            var face = Shapes.Empty("Face", go.transform).transform;
            face.localRotation = Quaternion.Euler(-15f, 0, 0);
            Shapes.Primitive(PrimitiveType.Cube, "Board", face, new Vector3(0, 0, 0.006f), new Vector3(0.46f, 0.17f, 0.01f), ctx.Theme.enamel);
            Shapes.Label("Title", face, new Vector3(0, 0.08f, 0), "<b>Dr. Mole says</b>", 0.11f, 0.42f);
            panel._caption = Shapes.Label("Caption", face, new Vector3(0, 0.02f, 0), "", 0.1f, 0.42f);
            panel._status = Shapes.Label("Status", face, new Vector3(0, -0.055f, 0), "", 0.08f, 0.42f);
            Shapes.Label("Badge", face, new Vector3(0.17f, -0.07f, 0), contentBadge, 0.06f, 0.12f);

            ctx.Guide.GuidanceStepChanged += panel.Show;
            panel.Show(ctx.Guide.Step);
            return panel;
        }

        void OnDestroy()
        {
            if (_ctx != null) _ctx.Guide.GuidanceStepChanged -= Show;
        }

        void Show(GuideStep step) => _caption.text = _ctx.Content.Captions.For(step);

        public void SetStatus(string text) => _status.text = text ?? "";

        public void Edit(GraphCommand command)
        {
            var result = _ctx.Editor.Apply(command, _ctx.Editor.Current.Revision);
            if (!result.Ok) SetStatus(result.Detail);
            else SetStatus("");
        }
    }
}
