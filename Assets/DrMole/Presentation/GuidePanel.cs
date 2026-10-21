using System;
using DrMole.Application;
using DrMole.Domain;
using TMPro;
using UnityEngine;

namespace DrMole.Presentation
{
    // F09 subset: short, skippable, replayable captions driven by GuideFlow, plus a truthful status line.
    public sealed class GuidePanel : MonoBehaviour
    {
        LabContext _ctx;
        TextMeshPro _caption;
        TextMeshPro _status;

        public event Action SwapSidesPressed;

        public static GuidePanel Create(LabContext ctx, Transform bench, Vector3 localPos, string contentBadge)
        {
            var go = Shapes.Empty("Guide Panel", bench, localPos);
            go.transform.localRotation = Quaternion.Euler(-15f, 0, 0);
            var panel = go.AddComponent<GuidePanel>();
            panel._ctx = ctx;
            Shapes.Primitive(PrimitiveType.Cube, "Board", go.transform, new Vector3(0, 0, 0.006f), new Vector3(0.46f, 0.2f, 0.01f), ctx.Theme.enamel);
            Shapes.Label("Title", go.transform, new Vector3(0, 0.08f, 0), "<b>Dr. Mole says</b>", 0.11f, 0.42f);
            panel._caption = Shapes.Label("Caption", go.transform, new Vector3(0, 0.02f, 0), "", 0.1f, 0.42f);
            panel._status = Shapes.Label("Status", go.transform, new Vector3(0, -0.055f, 0), "", 0.08f, 0.42f);
            Shapes.Label("Badge", go.transform, new Vector3(0.17f, -0.09f, 0), contentBadge, 0.06f, 0.12f);

            var skip = PokeButton.Create("Skip", go.transform, new Vector3(-0.17f, -0.135f, -0.01f), new Vector2(0.08f, 0.035f), "Skip intro", ctx.Theme);
            skip.Pressed += ctx.Guide.Skip;
            var replay = PokeButton.Create("Replay", go.transform, new Vector3(-0.08f, -0.135f, -0.01f), new Vector2(0.08f, 0.035f), "Replay", ctx.Theme);
            replay.Pressed += ctx.Guide.Replay;
            var undo = PokeButton.Create("Undo", go.transform, new Vector3(0.04f, -0.135f, -0.01f), new Vector2(0.07f, 0.035f), "Undo", ctx.Theme);
            undo.Pressed += () => panel.Edit(new GraphCommand.Undo());
            var reset = PokeButton.Create("Reset", go.transform, new Vector3(0.12f, -0.135f, -0.01f), new Vector2(0.07f, 0.035f), "Reset", ctx.Theme);
            reset.Pressed += () => panel.Edit(new GraphCommand.Reset());
            var swap = PokeButton.Create("Swap Sides", go.transform, new Vector3(0.195f, -0.135f, -0.01f), new Vector2(0.07f, 0.035f), "Swap sides", ctx.Theme);
            swap.Pressed += () => panel.SwapSidesPressed?.Invoke();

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

        void Edit(GraphCommand command)
        {
            var result = _ctx.Editor.Apply(command, _ctx.Editor.Current.Revision);
            if (!result.Ok) SetStatus(result.Detail);
            else SetStatus("");
        }
    }
}
