using System;
using System.Collections.Generic;
using UnityEngine.EventSystems;
using UnityEngine;
using UnityEngine.UI;

// The row of ability buttons of the selected unit. Knows nothing about the map or the network:
// it only builds buttons from UnitDef.abilities and reports which one was pressed.
public class ActionPanel : MonoBehaviour {
    [Tooltip("Legacy UI Button with a child Text")]
    public Button buttonPrefab;
    [Tooltip("Parent of the buttons (put a Horizontal Layout Group on it). Empty = this object.")]
    public Transform container;

    public Color normalColor = Color.white;
    public Color activeColor = new Color(1f, 0.85f, 0.3f);

    public event Action<AbilityId> OnAbilityPicked;

    private readonly Dictionary<AbilityId, Button> buttons = new Dictionary<AbilityId, Button>();
    private readonly Dictionary<KeyCode, AbilityId> hotkeys = new Dictionary<KeyCode, AbilityId>();

    private Transform Container { get { return container != null ? container : transform; } }


    // The same as pressing the button. Not while the player types in an input field.
    private void Update() {
        if (hotkeys.Count == 0 || IsTyping()) return;

        foreach (var pair in hotkeys) {
            if (Input.GetKeyDown(pair.Key)) {
                OnAbilityPicked?.Invoke(pair.Value);
                break;
            }
        }
    }

    private static bool IsTyping() {
        if (EventSystem.current == null) return false;

        GameObject selected = EventSystem.current.currentSelectedGameObject;
        if (selected == null) return false;

        InputField field = selected.GetComponent<InputField>();
        return field != null && field.isFocused;
    }

    public void Show(UnitDef def) {
        Clear();
        if (def == null) return;

        Dictionary<AbilityId, char> keys = Hotkeys.Assign(def.abilities);
        bool showKeys = !Application.isMobilePlatform; // there is no keyboard on a phone

        foreach (AbilityId id in def.abilities) {
            AbilityDef ability = AbilityDefs.Get(id);
            if (ability == null) continue;

            Button button = Instantiate(buttonPrefab, Container);
            button.gameObject.name = "Ability_" + id;

            Text label = button.GetComponentInChildren<Text>();
            char key;
            bool hasKey = keys.TryGetValue(id, out key);
            if (label != null) label.text = hasKey && showKeys ? $"[{key}] {ability.name}" : ability.name;
            if (hasKey) hotkeys[(KeyCode)Enum.Parse(typeof(KeyCode), key.ToString())] = id;

            AbilityId captured = id;
            button.onClick.AddListener(() => OnAbilityPicked?.Invoke(captured));

            buttons[id] = button;
        }
    }

    public void Hide() {
        Clear();
    }

    // The button of the ability that waits for a tile (None = no highlight).
    public void Highlight(AbilityId active) {
        foreach (var pair in buttons) {
            if (pair.Value != null && pair.Value.image != null)
                pair.Value.image.color = pair.Key == active ? activeColor : normalColor;
        }
    }

    private void Clear() {
        foreach (var button in buttons.Values) {
            if (button != null) Destroy(button.gameObject);
        }
        buttons.Clear();
        hotkeys.Clear();
    }
}