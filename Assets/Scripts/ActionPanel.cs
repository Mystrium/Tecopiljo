using System;
using System.Collections.Generic;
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

    private Transform Container { get { return container != null ? container : transform; } }

    public void Show(UnitDef def) {
        Clear();
        if (def == null) return;

        foreach (AbilityId id in def.abilities) {
            AbilityDef ability = AbilityDefs.Get(id);
            if (ability == null) continue;

            Button button = Instantiate(buttonPrefab, Container);
            button.gameObject.name = "Ability_" + id;

            Text label = button.GetComponentInChildren<Text>();
            if (label != null) label.text = ability.name;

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
    }
}