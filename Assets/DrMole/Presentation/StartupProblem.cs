using UnityEngine;

namespace DrMole.Presentation
{
    // F16: when the lab cannot start (missing or invalid bundled content), a plain board in front of the user says
    // what happened and what to do, instead of an empty passthrough room.
    public static class StartupProblem
    {
        public static GameObject Show(LabTheme theme, string headline, string detail)
        {
            var go = Shapes.Empty("Startup Problem", null);
            var cam = Camera.main;
            if (cam != null)
            {
                var forward = Vector3.ProjectOnPlane(cam.transform.forward, Vector3.up);
                if (forward.sqrMagnitude < 1e-4f) forward = Vector3.forward;
                forward.Normalize();
                go.transform.SetPositionAndRotation(cam.transform.position + forward * 0.6f, Quaternion.LookRotation(forward, Vector3.up));
            }
            VillageUI.Primitive(PrimitiveType.Cube, "Board", go.transform, new Vector3(0, 0, 0.008f), new Vector3(0.5f, 0.26f, 0.01f), VillageUI.Paper(theme));
            Shapes.Fit(VillageUI.Label("Headline", go.transform, new Vector3(0, 0.06f, 0), "<b>" + headline + "</b>", 0.14f, 0.46f), new Vector2(0.46f, 0.06f));
            Shapes.Fit(VillageUI.Label("Detail", go.transform, new Vector3(0, -0.045f, 0), detail, 0.09f, 0.46f), new Vector2(0.46f, 0.13f));
            return go;
        }
    }
}
