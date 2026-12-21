using UnityEngine;

public class UnitView : MonoBehaviour {
    [System.NonSerialized] public NetUnit state;

    private SpriteRenderer spriteRenderer;
    private Vector3 baseScale = Vector3.one;
    [Header("Unique Unit Mask")]
    public Texture2D unitMaskTexture; 
    private MaterialPropertyBlock propBlock;

    [Header("Audio")]
    public AudioSource audioSource;
    public AudioClip hitSound;
    public AudioClip deathSound;

    public void Initialize(NetUnit serverData) {
        if (audioSource == null) {
            audioSource = GetComponent<AudioSource>();
        }
        this.state = serverData;
        baseScale = transform.localScale;

        spriteRenderer = GetComponent<SpriteRenderer>();

        if (spriteRenderer != null) {
            if (propBlock == null)
                propBlock = new MaterialPropertyBlock();

            spriteRenderer.GetPropertyBlock(propBlock);

            propBlock.SetColor("_PlayerColor", playerColor(serverData.playerIdx));

            if (unitMaskTexture != null)
                propBlock.SetTexture("_Mask", unitMaskTexture);

            spriteRenderer.SetPropertyBlock(propBlock);
        }

        if (audioSource == null) {
            audioSource = GetComponent<AudioSource>();
        }

        UpdateVisuals();
    }

    public void UpdateData(NetUnit newData) {
        this.state = newData;
        UpdateVisuals();
    }

    private void UpdateVisuals() {
        // healthBar.SetValue(state.curHealth);
        // some unit rerender
        Debug.Log($"Unit {state.unitId} updated. HP: {state.curHealth}");
    }

    public void Select() {
        transform.localScale = baseScale * 1.05f;
        transform.position += new Vector3(0, 0.2f, 0);
    }

    public void Deselect() {
        transform.localScale = baseScale;
        transform.position -= new Vector3(0, 0.2f, 0);
    }

    // false: the unit is in the fog (an enemy that nobody sees): not drawn, not clickable, silent.
    public bool IsVisible { get; private set; } = true;

    public void SetVisible(bool visible) {
        if (IsVisible == visible) return;
        IsVisible = visible;

        foreach (Renderer r in GetComponentsInChildren<Renderer>(true))
            r.enabled = visible;
    }

    public void PlayHitSound() {
        if (IsVisible && audioSource != null && hitSound != null) {
            audioSource.PlayOneShot(hitSound);
        }
    }

    public void Kill() {
        float delay = 0f;
        if (IsVisible && audioSource != null && deathSound != null) {
            audioSource.PlayOneShot(deathSound);
            delay = deathSound.length;
        }

        if (spriteRenderer != null)
            spriteRenderer.enabled = false;

        Destroy(gameObject, delay);
    }

    private Color playerColor(int playerId) {
        switch(playerId) {
            case 0: return Color.cyan;
            case 1: return Color.red;
            case 2: return Color.green;
            case 3: return Color.blue;
            case 4: return Color.yellow;
            case 5: return Color.white;
            default: return Color.magenta;
        }
    }
}