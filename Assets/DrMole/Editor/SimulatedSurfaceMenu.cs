using DrMole.App;
using UnityEditor;

namespace DrMole.Editor
{
    // Chooses what the Editor-only SimulatedSurfaceSource reports on the next play-mode start,
    // and drives table removal and recenter while playing.
    public static class SimulatedSurfaceMenu
    {
        const string Root = "DrMole/Simulate Surface/";

        [MenuItem(Root + "Off", false, 0)] static void Off() => SimulatedSurfaceSource.EditorMode = SimulatedSurface.Off;
        [MenuItem(Root + "Table", false, 1)] static void Table() => SimulatedSurfaceSource.EditorMode = SimulatedSurface.Table;
        [MenuItem(Root + "No Table", false, 2)] static void NoTable() => SimulatedSurfaceSource.EditorMode = SimulatedSurface.NoTable;
        [MenuItem(Root + "Permission Denied", false, 3)] static void Denied() => SimulatedSurfaceSource.EditorMode = SimulatedSurface.Denied;

        [MenuItem(Root + "Off", true)] static bool OffCheck() => Check(SimulatedSurface.Off);
        [MenuItem(Root + "Table", true)] static bool TableCheck() => Check(SimulatedSurface.Table);
        [MenuItem(Root + "No Table", true)] static bool NoTableCheck() => Check(SimulatedSurface.NoTable);
        [MenuItem(Root + "Permission Denied", true)] static bool DeniedCheck() => Check(SimulatedSurface.Denied);

        [MenuItem(Root + "Toggle Table Present (Play Mode)", false, 20)]
        static void ToggleTable()
        {
            var source = SimulatedSurfaceSource.Active;
            source.TablePresent = !source.TablePresent;
        }

        [MenuItem(Root + "Recenter (Play Mode)", false, 21)]
        static void Recenter() => SimulatedSurfaceSource.Active.Recenter();

        [MenuItem(Root + "Toggle Table Present (Play Mode)", true)]
        [MenuItem(Root + "Recenter (Play Mode)", true)]
        static bool PlayingCheck() => EditorApplication.isPlaying && SimulatedSurfaceSource.Active != null;

        static bool Check(SimulatedSurface mode)
        {
            Menu.SetChecked(Root + Label(mode), SimulatedSurfaceSource.EditorMode == mode);
            return true;
        }

        static string Label(SimulatedSurface mode)
        {
            switch (mode)
            {
                case SimulatedSurface.Table: return "Table";
                case SimulatedSurface.NoTable: return "No Table";
                case SimulatedSurface.Denied: return "Permission Denied";
                default: return "Off";
            }
        }
    }
}
