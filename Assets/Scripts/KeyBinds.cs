using UnityEngine.InputSystem;
using System.Collections.Generic;
using UnityEngine;

// KeyBinds hands out actions and keeps track of them for the keybinds menu and saving.
// Other scripts LEASE the actions they need, once, as a static field:
//
//     public static readonly InputAction NextWeapon = KeyBinds.Lease("NextWeapon", "<Keyboard>/rightArrow");
//     public static readonly InputAction Pause = KeyBinds.Lease("Pause", "<Keyboard>/p", "<Keyboard>/escape");
//     public static readonly InputAction Move = KeyBinds.LeaseAxis("Move", "<Keyboard>/w", "<Keyboard>/s", "<Keyboard>/a", "<Keyboard>/d");
//
// Read them the same as before: NextWeapon.WasPressedThisFrame(), Move.ReadValue<Vector2>()
public static class KeyBinds
{
    // every leased action, in the order they were leased
    static readonly List<InputAction> leased = new List<InputAction>();

    static InputAction Find(string name)
    {
        foreach (InputAction action in leased)
            if (action.name == name) return action;
        return null;
    }

    // ===================================================================== leasing
    // A button. Every key passed becomes one binding (Pause: P and Esc).
    // Leasing a name that's already leased returns that same action.
    public static InputAction Lease(string name, params string[] keys)
    {
        InputAction action = Find(name);
        if (action != null) return action;

        action = new InputAction(name, InputActionType.Button);
        foreach (string key in keys) action.AddBinding(key);
        return Finish(action);
    }

    // A value read every frame, e.g. Aim = "<Mouse>/position". Read with ReadValue<Vector2>().
    public static InputAction LeaseValue(string name, string key)
    {
        InputAction action = Find(name);
        if (action != null) return action;

        action = new InputAction(name, InputActionType.Value, key);
        return Finish(action);
    }

    // A 2D direction from 4 keys (WASD). Read with ReadValue<Vector2>().
    public static InputAction LeaseAxis(string name, string up, string down, string left, string right)
    {
        InputAction action = Find(name);
        if (action != null) return action;

        action = new InputAction(name, InputActionType.Value, expectedControlType: "Vector2");
        action.AddCompositeBinding("2DVector")
            .With("Up", up)
            .With("Down", down)
            .With("Left", left)
            .With("Right", right);
        return Finish(action);
    }

    // all bindings added -> apply saved keys, add it to the menu, switch it on
    static InputAction Finish(InputAction action)
    {
        Load(action);
        leased.Add(action);
        BuildRows();
        action.Enable();
        return action;
    }

    // ===================================================================== keybinds menu
    // One row = one key of one action. Move gets 4 rows, Pause gets 2 (P and Esc).
    public class Row
    {
        public InputAction action;
        public int index;                 // which binding of the action
        public string label;
    }

    public static readonly List<Row> Rows = new List<Row>();

    static void BuildRows()
    {
        Rows.Clear();
        foreach (InputAction action in leased)
        {
            if (action.type == InputActionType.Value && action.bindings.Count == 1) continue;   // Aim etc., nothing to rebind

            int extra = 0;
            for (int i = 0; i < action.bindings.Count; i++)
            {
                InputBinding b = action.bindings[i];
                if (b.isComposite) continue;          // the "2DVector" header itself isn't a key

                Row r = new Row();
                r.action = action;
                r.index = i;
                if (b.isPartOfComposite) r.label = action.name + " " + b.name;   // "Move Up"
                else r.label = extra == 0 ? action.name : action.name + " (alt)";     // "Pause (alt)"
                if (!b.isPartOfComposite) extra++;
                Rows.Add(r);
            }
        }
    }

    // Text for the menu, e.g. "P", "Escape", "Left Button"
    public static string KeyText(Row r)
    {
        return r.action.GetBindingDisplayString(r.index);
    }

    // ===================================================================== rebinding
    static InputActionRebindingExtensions.RebindingOperation op;
    public static bool IsRebinding { get { return op != null; } }

    // Frame the last rebind ended on. The menu ignores input on that frame,
    // so the key you just pressed (Enter, Esc ...) doesn't also act as a menu key.
    public static int LastRebindFrame = -1;

    public static void StartRebind(Row r)
    {
        if (op != null) return;

        r.action.Disable();               // an action has to be off while it is rebound
        op = r.action.PerformInteractiveRebinding(r.index)
            .WithControlsExcluding("<Mouse>/position")    // moving the mouse shouldn't count as a key
            .WithControlsExcluding("<Mouse>/delta")
            .WithCancelingThrough("<Keyboard>/escape")    // Esc = cancel, keep the old key
            .OnComplete(o => FinishRebind(r))
            .OnCancel(o => FinishRebind(r))
            .Start();
    }

    static void FinishRebind(Row r)
    {
        op.Dispose();
        op = null;
        r.action.Enable();
        LastRebindFrame = Time.frameCount;
        Save();
    }

    public static void ResetAll()
    {
        foreach (InputAction action in leased)
        {
            action.RemoveAllBindingOverrides();
            for (int i = 0; i < action.bindings.Count; i++)
                PlayerPrefs.DeleteKey(SaveKey(action, i));
        }
        PlayerPrefs.Save();
    }

    // ===================================================================== saving
    // Saved in PlayerPrefs as one key per changed binding, by position:
    //   "keybind_Pause_1" = "<Keyboard>/backspace"
    // Not Unity's SaveBindingOverridesAsJson: that saves by binding id, and bindings made in code
    // get a NEW random id every time you press Play, so the saved overrides could never be found again.
    static string SaveKey(InputAction action, int index)
    {
        return "keybind_" + action.name + "_" + index;
    }

    static void Save()
    {
        foreach (InputAction action in leased)
        {
            for (int i = 0; i < action.bindings.Count; i++)
            {
                string path = action.bindings[i].overridePath;
                if (string.IsNullOrEmpty(path)) PlayerPrefs.DeleteKey(SaveKey(action, i));
                else PlayerPrefs.SetString(SaveKey(action, i), path);
            }
        }
        PlayerPrefs.Save();
    }

    static void Load(InputAction action)
    {
        for (int i = 0; i < action.bindings.Count; i++)
        {
            string path = PlayerPrefs.GetString(SaveKey(action, i), "");
            if (path != "") action.ApplyBindingOverride(i, path);
        }
    }
}
