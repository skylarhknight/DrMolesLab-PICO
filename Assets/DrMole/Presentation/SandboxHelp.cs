using DrMole.Application;
using DrMole.Domain;

namespace DrMole.Presentation
{
    // F09 text: one hint per interaction skill, and contextual help for the structure in hand. Each line matches
    // the gesture the lab actually implements (EXPERIENCE <interaction_contract>).
    public static class SandboxHelp
    {
        public static string Hint(HintSkill skill)
        {
            switch (skill)
            {
                case HintSkill.Take: return "<b>Take an atom.</b> Pinch a bright tile on the periodic table and pull it out.";
                case HintSkill.Join: return "<b>Join.</b> Bring an atom with an open site close to another until the connector shows, then let go.";
                case HintSkill.Move: return "<b>Move.</b> Grab a model anywhere, move it, and let go to leave it there.";
                case HintSkill.Detach: return "<b>Detach.</b> Hold a model with both hands and pull an atom away, or dock it on the cradle and pull one off.";
                default: return "<b>Undo.</b> Turn your palm up and choose Undo to step back; Redo brings it back.";
            }
        }

        // Tool the hint points at (GuideCue), or null; Undo points at the menu palm instead.
        public static string Target(HintSkill skill)
        {
            switch (skill)
            {
                case HintSkill.Take: return "Periodic Table";
                case HintSkill.Detach: return "Construction Cradle";
                default: return null;
            }
        }

        public static string Held(LabContext ctx, ModelView model)
        {
            var ws = ctx.Editor.Current;
            var component = ws.ComponentOf(model.Atoms[0].AtomId);
            var recognition = ctx.Content.Catalog.Recognize(component);
            int open = 0;
            foreach (var atom in component.Atoms) open += ws.FreeConnections(atom.Id);
            var systematic = recognition.Status == RecognitionStatus.Recognized ? null
                : Nomenclature.Name(component, e => ctx.Content.Card(e)?.Name ?? e.ToString());
            string name = component.Atoms.Count == 1 ? component.Atoms[0].Element.ToString()
                : recognition.Status == RecognitionStatus.Recognized ? recognition.Compound.DisplayName + " (" + component.Formula() + ")"
                : systematic?.Name != null ? systematic.Name + " (" + component.Formula() + ", named by rule)"
                : component.Formula();
            string text = $"<b>Holding {name}.</b> ";
            if (open > 0)
                text += $"{open} open connection site{(open == 1 ? "" : "s")}: bring one near another atom until the connector shows, then let go to join.";
            else
                text += "Complete: no open sites. To change it, hold it with both hands and pull an atom away, or dock it on the cradle.";
            if (systematic?.Suggestion != null) text += " " + systematic.Suggestion;
            if (recognition.Status == RecognitionStatus.StereoUnspecified)
                text += " Dock it and tap its stereocentre to choose which isomer it is.";
            return text;
        }
    }
}
