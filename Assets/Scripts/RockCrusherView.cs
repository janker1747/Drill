using TMPro;
using UnityEngine;
using UnityEngine.UI;

public sealed class RockCrusherView : MonoBehaviour
{
    [System.Serializable] public sealed class FragmentSet { public int typeId; public Sprite[] pieces; }
    private sealed class Particle
    {
        public Image Image;
        public RectTransform Rect;
        public bool Active, Coin;
        public float Age, Duration, Spin;
        public Vector2 Start, Position, Velocity;
        public long Amount;
    }
    [SerializeField] private RockEconomy economy;
    [SerializeField] private Image[] rockSlots, coinSlots;
    [SerializeField] private FragmentSet[] fragmentSets;
    [SerializeField] private Sprite coinSprite;
    [SerializeField] private RectTransform machine, outlet, collectionTarget;
    [SerializeField] private Image activityLight;
    [SerializeField] private TMP_Text earnedLabel, walletLabel, statusLabel;
    [SerializeField] private TMP_Text bonusLabel;
    [SerializeField, Range(24, 240)] private int maxVisualPieces = 180;
    [SerializeField, Min(0.01f)] private float emissionInterval = 0.025f;
    private Particle[] rocks, coins;
    private long[] remaining, remainingCoins;
    private int[] visuals;
    private RunRockInventory inventory;
    private int nextEntry, nextRock, nextCoin, emitted;
    private float emissionTime, phase;
    private long displayedCoins, walletBefore, walletTotal;
    private Vector2 machineRest;
    private bool playing, initialized;
    public bool IsPlaying => playing;
    public long DisplayedCoins => displayedCoins;
    public int ActiveParticleCount { get; private set; }

    // Invoked by the always-active HUD before death, even while this panel is inactive.
    public void Prewarm()
    {
        if (initialized) return;
        if (economy == null) economy = FindFirstObjectByType<RockEconomy>();
        rocks = Prepare(rockSlots, false); coins = Prepare(coinSlots, true);
        int count = economy != null && economy.Inventory != null ? economy.Inventory.EntryCount : 0;
        remaining = new long[count]; remainingCoins = new long[count]; visuals = new int[count];
        if (machine != null) machineRest = machine.anchoredPosition;
        initialized = true;
    }
    private static Particle[] Prepare(Image[] images, bool coin)
    {
        var slots = new Particle[images?.Length ?? 0];
        for (int i = 0; i < slots.Length; i++)
        {
            slots[i] = new Particle { Image = images[i], Rect = images[i].rectTransform, Coin = coin };
            images[i].gameObject.SetActive(false); images[i].raycastTarget = false;
        }
        return slots;
    }
    private void OnEnable()
    {
        if (!Application.isPlaying) return;
        Prewarm();
        inventory = economy != null ? economy.Inventory : null;
        if (inventory == null || !inventory.Frozen) return;
        displayedCoins = 0; emitted = nextEntry = nextRock = nextCoin = 0; phase = emissionTime = 0f;
        int nonempty = 0;
        for (int i = 0; i < inventory.EntryCount; i++) if (inventory.Get(i).Count > 0) nonempty++;
        int budget = Mathf.Max(nonempty, maxVisualPieces);
        int extra = Mathf.Max(0, budget - nonempty);
        for (int i = 0; i < inventory.EntryCount; i++)
        {
            var entry = inventory.Get(i);
            remaining[i] = entry.Count; remainingCoins[i] = entry.Coins;
            visuals[i] = entry.Count == 0 ? 0 : (int)System.Math.Min(entry.Count, 1 + (long)((double)entry.Count / System.Math.Max(1, inventory.TotalRocks) * extra));
        }
        playing = inventory.TotalRocks > 0;
        walletTotal = economy.Progression.Balance;
        walletBefore = System.Math.Max(0, walletTotal - inventory.Coins);
        UpdateLabels();
        if (!playing) Complete();
    }
    private void OnDisable()
    {
        playing = false;
        if (initialized) HideAll();
    }
    private Sprite Piece(int id, int variant)
    {
        if (fragmentSets == null) return null;
        foreach (var set in fragmentSets)
        {
            if (set.typeId != id || set.pieces == null || set.pieces.Length == 0) continue;
            for (int i = 0; i < set.pieces.Length; i++)
            {
                Sprite result = set.pieces[(variant + i) % set.pieces.Length];
                if (result != null) return result;
            }
        }
        return null;
    }
    private void Update() => Advance(Time.unscaledDeltaTime);
    private void Advance(float deltaTime)
    {
        if (!playing) return;
        phase += deltaTime;
        if (machine != null) machine.anchoredPosition = machineRest + new Vector2(Mathf.Round(Mathf.Sin(phase * 47f)) * .5f, Mathf.Round(Mathf.Sin(phase * 61f)) * .5f);
        if (activityLight != null) activityLight.color = (int)(phase * 8f) % 2 == 0 ? new Color32(99,199,77,255) : new Color32(36,91,47,255);
        emissionTime += deltaTime;
        // Bound work after a suspended browser tab; visual progress catches up over frames.
        for (int i = 0; i < 8 && emissionTime >= emissionInterval; i++)
        {
            emissionTime -= emissionInterval;
            if (!Emit()) break;
        }
        foreach (var particle in rocks) TickParticle(particle, deltaTime);
        foreach (var particle in coins) TickParticle(particle, deltaTime);
        bool pending = false;
        foreach (int amount in visuals) pending |= amount > 0;
        if (!pending && ActiveParticleCount == 0) Complete();
    }
    private bool Emit()
    {
        if (remaining.Length == 0) return false;
        for (int i = 0; i < remaining.Length; i++)
        {
            int index = (nextEntry + i) % remaining.Length;
            if (visuals[index] <= 0) continue;
            var entry = inventory.Get(index);
            long batch = remaining[index] / visuals[index];
            long value = visuals[index] == 1 ? remainingCoins[index] : (long)((double)remainingCoins[index] * batch / remaining[index]);
            remaining[index] -= batch; remainingCoins[index] -= value; visuals[index]--;
            nextEntry = (index + 1) % remaining.Length;
            Sprite sprite = Piece(entry.TypeId, entry.VariantIndex);
            if (sprite == null || rocks.Length == 0) { AddDisplayed(value); return true; }
            Particle slot = rocks[nextRock++ % rocks.Length];
            if (slot.Active) Crush(slot);
            else ActiveParticleCount++;
            float x = ((emitted++ * 31) % 106) - 53f;
            slot.Image.sprite = sprite; slot.Image.color = Color.white;
            slot.Position = new Vector2(x, 91f + (emitted % 4) * 5f);
            slot.Velocity = new Vector2(-x * .7f, -12f);
            slot.Spin = (emitted % 2 == 0 ? 1f : -1f) * (150f + emitted % 120);
            slot.Age = 0f; slot.Amount = value; slot.Active = true;
            slot.Rect.anchoredPosition = slot.Position; slot.Rect.localScale = Vector3.one;
            slot.Rect.localRotation = Quaternion.identity; slot.Image.gameObject.SetActive(true);
            return true;
        }
        return false;
    }
    private void TickParticle(Particle slot, float dt)
    {
        if (!slot.Active) return;
        slot.Age += dt;
        if (slot.Coin)
        {
            float t = Mathf.Clamp01(slot.Age / slot.Duration);
            // Resolve the destination in the same local space every frame: resize-safe.
            Vector2 target = collectionTarget != null ? (Vector2)slot.Rect.parent.InverseTransformPoint(collectionTarget.position) : new Vector2(57,-93);
            slot.Rect.anchoredPosition = Vector2.Lerp(slot.Start, target, t * t) + Vector2.right * Mathf.Sin(t * Mathf.PI) * slot.Spin;
            slot.Rect.localScale = new Vector3(Mathf.Max(0.2f, Mathf.Abs(Mathf.Cos(slot.Age * 17f))), 1, 1);
            if (t >= 1f) { AddDisplayed(slot.Amount); Release(slot); }
        }
        else
        {
            slot.Velocity += Vector2.down * (210f * dt);
            slot.Position += slot.Velocity * dt;
            slot.Rect.anchoredPosition = slot.Position;
            slot.Rect.localRotation = Quaternion.Euler(0, 0, slot.Age * slot.Spin);
            // Funnel toward the slit; the opaque lid hides the last part of entry.
            if (slot.Position.y < 60f) slot.Position.x = Mathf.MoveTowards(slot.Position.x, 0f, dt * 170f);
            slot.Rect.anchoredPosition = slot.Position;
            slot.Rect.localScale = Vector3.one;
            if (slot.Position.y <= 28f) { Crush(slot); Release(slot); }
        }
    }
    private void Crush(Particle rock)
    {
        if (rock.Amount <= 0) return;
        if (coins.Length == 0 || coinSprite == null) { AddDisplayed(rock.Amount); return; }
        Particle coin = coins[nextCoin++ % coins.Length];
        if (coin.Active) AddDisplayed(coin.Amount);
        else ActiveParticleCount++;
        coin.Active = true; coin.Amount = rock.Amount; coin.Age = 0;
        coin.Spin = (nextCoin % 3 - 1) * 2f;
        coin.Duration = 0.5f + nextCoin % 3 * 0.07f;
        coin.Start = outlet != null ? (Vector2)coin.Rect.parent.InverseTransformPoint(outlet.position) : new Vector2(57,-55);
        coin.Image.sprite = coinSprite; coin.Image.color = Color.white;
        coin.Rect.anchoredPosition = coin.Start; coin.Rect.localScale = Vector3.one;
        coin.Image.gameObject.SetActive(true);
    }
    private void Release(Particle slot)
    {
        slot.Active = false; slot.Image.gameObject.SetActive(false); ActiveParticleCount--;
    }
    private void AddDisplayed(long amount)
    {
        displayedCoins = System.Math.Min(inventory.Coins, displayedCoins > long.MaxValue - amount ? long.MaxValue : displayedCoins + amount);
        UpdateLabels();
    }
    private void UpdateLabels()
    {
        if (walletLabel != null) walletLabel.text = "ВСЕГО " + System.Math.Min(walletTotal, walletBefore > long.MaxValue - displayedCoins ? long.MaxValue : walletBefore + displayedCoins);
        if (earnedLabel != null) earnedLabel.text = "+ " + displayedCoins;
        if (statusLabel != null) statusLabel.text = playing ? "ПЕРЕРАБОТКА" : "ГОТОВО";
        if (bonusLabel != null) bonusLabel.text=inventory!=null&&inventory.BonusCoins>0?"ПОРОДЫ "+inventory.RockCoins+"  +  БОНУСЫ "+inventory.BonusCoins:"";
    }
    private void HideAll()
    {
        foreach (var slot in rocks) { slot.Active = false; slot.Image.gameObject.SetActive(false); }
        foreach (var slot in coins) { slot.Active = false; slot.Image.gameObject.SetActive(false); }
        ActiveParticleCount = 0;
        if (machine != null) machine.anchoredPosition = machineRest;
        if (activityLight != null) activityLight.color = new Color32(99,199,77,255);
    }
    public void Complete()
    {
        if (inventory == null) return;
        playing = false; HideAll(); displayedCoins = inventory.Coins; UpdateLabels();
    }
}
