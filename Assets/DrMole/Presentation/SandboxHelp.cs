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
                case HintSkill.Take: return LabInput.Pick("<b>Take an atom.</b> Pinch a bright tile on the periodic table and pull it out.",
                    "<b>Take an atom.</b> Point at a bright tile on the periodic table, hold grip and pull it out.");
                case HintSkill.Join: return "<b>Join.</b> Bring an atom with an open site close to another until the connector shows, then let go.";
                case HintSkill.Move: return "<b>Move.</b> Grab a model anywhere, move it, and let go to leave it there.";
                case HintSkill.Detach: return LabInput.Pick("<b>Detach.</b> Hold a model with both hands and pull an atom away, or dock it on the cradle and pull one off.",
                    "<b>Detach.</b> Hold a model with both controllers and pull an atom away, or dock it on the cradle and pull one off.");
                default: return LabInput.Pick("<b>Undo.</b> Turn the back of your hand toward you and choose Undo to step back; Redo brings it back.",
                    "<b>Undo.</b> Press the menu button and choose Undo to step back; Redo brings it back.");
            }
        }

        // F09 progressive help: after LevelSeconds on the same tip, more step-by-step detail (level 2), then the
        // controller way and where to see it done (level 3). Level 1 is Hint alone.
        public static float LevelSeconds = 25f;
        public const int Levels = 3;

        public static string More(HintSkill skill, int level)
        {
            if (level < 2) return null;
            if (LabInput.UsingControllers) return ControllerMore(skill, level);
            string detail;
            switch (skill)
            {
                case HintSkill.Take: detail = "Bright tiles can be built with. Hold your thumb and finger together on the tile, then move your hand away about a hand's width."; break;
                case HintSkill.Join: detail = "Atoms with a free site show it. Hold your model, touch its atom to another model's atom: a dashed line means they fit. Open your hand to bond."; break;
                case HintSkill.Move: detail = "Grab the model by any atom, carry it a little way and open your hand."; break;
                case HintSkill.Detach: detail = "Easiest with one hand: put a model in the cradle (it docks), pinch one atom and pull until the bond turns red, then let go."; break;
                default: detail = "Raise your menu hand and turn its back toward you, like checking a watch, to open the bubble menu, then poke the arrow pointing left."; break;
            }
            if (level >= 3)
                detail += skill == HintSkill.Undo
                    ? " With a controller, press its menu button instead."
                    : " With a controller, point at it and hold grip. Start screen Help and about lists every gesture.";
            return detail;
        }

        // The same levels for a controller in hand: grip grabs, trigger presses, the menu button opens the menu.
        static string ControllerMore(HintSkill skill, int level)
        {
            string detail;
            switch (skill)
            {
                case HintSkill.Take: detail = "Bright tiles can be built with. Point the controller at the tile, hold grip, then move the controller away about a hand's width."; break;
                case HintSkill.Join: detail = "Atoms with a free site show it. Hold your model with grip, touch its atom to another model's atom: a dashed line means they fit. Release grip to bond."; break;
                case HintSkill.Move: detail = "Hold grip on any atom of the model, carry it a little way and release grip."; break;
                case HintSkill.Detach: detail = "Easiest with one controller: put a model in the cradle (it docks), hold grip on one atom and pull until the bond turns red, then release."; break;
                default: detail = "Press the menu button on your menu-hand controller to open the bubble menu, then point at the arrow pointing left and pull the trigger."; break;
            }
            if (level >= 3) detail += " Start screen Help and about lists every gesture.";
            return detail;
        }

        // Tool the hint points at (GuideCue), or null; Undo points at the menu hand instead.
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
