using System.Text;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using UnityEngine.XR.Interaction.Toolkit.Inputs;
using UnityEngine.XR.Interaction.Toolkit.Interactors;

namespace DrMole.Presentation
{
    // Diagnostics for hand input on new runtimes (PICO emulator, devices): which hand devices exist and what
    // they report, and whether each XRI interactor is enabled, hovering or selecting.
    public static class InputProbe
    {
        static readonly StringBuilder Text = new StringBuilder();

        public static string Describe()
        {
            Text.Clear();
            Text.Append("hands[").Append(HandPoses.Describe()).Append("] devices[");
            foreach (var device in InputSystem.devices)
            {
                var layout = device.layout;
                if (!layout.Contains("Hand") && !layout.Contains("Controller")) continue;
                Text.Append(layout).Append(' ').Append(string.Join("/", device.usages)).Append(':');
                Text.Append(" tracked=").Append(Read(device, "isTracked"));
                Text.Append(" pinch=").Append(Read(device, "pinchValue")).Append('/').Append(Read(device, "pinchTouched"));
                Text.Append(" grasp=").Append(Read(device, "graspValue"));
                Text.Append(" grip=").Append(Read(device, "grip")).Append("; ");
            }
            Text.Append("] mode=");
            Text.Append(XRInputModalityManager.currentInputMode.Value);
            Text.Append(" interactors[");
            foreach (var interactor in Object.FindObjectsByType<XRBaseInputInteractor>(FindObjectsSortMode.None))
            {
                if (!interactor.isActiveAndEnabled) continue;
                Text.Append(interactor.transform.parent != null ? interactor.transform.parent.name : "").Append('/')
                    .Append(interactor.name).Append(" hover=").Append(interactor.interactablesHovered.Count)
                    .Append(" selectInput=").Append(interactor.isSelectActive)
                    .Append(" selected=").Append(interactor.interactablesSelected.Count).Append("; ");
            }
            return Text.Append(']').ToString();
        }

        static string Read(InputDevice device, string control)
        {
            var c = device.TryGetChildControl(control);
            switch (c)
            {
                case ButtonControl button: return button.isPressed ? "1" : "0";
                case AxisControl axis: return axis.ReadValue().ToString("0.00");
                case null: return "-";
                default: return "?";
            }
        }
    }
}
