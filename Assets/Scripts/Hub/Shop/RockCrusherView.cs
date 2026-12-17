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
        public Vector2 Start;
        public long Amount, Stones;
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
    private CrusherWindowLayout layout;
    private CrusherStationGraphic conveyor;
    private GameAudio audioFeedback;
    private long unprocessed;
    private float interval, coinPulse;
    private bool labelsDirty;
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
        audioFeedback = FindFirstObjectByType<GameAudio>();
        layout = GetComponent<CrusherWindowLayout>();
        layout?.Prepare(earnedLabel, walletLabel, bonusLabel);
        if (machine != null)
        {
            machineRest = machine.anchoredPosition;
            var belt = CrusherWindowLayout.NewRect("Ore feeder", machine.parent, new(210, 212));
            belt.SetAsFirstSibling();
            conveyor = belt.gameObject.AddComponent<CrusherStationGraphic>();
            conveyor.raycastTarget = false;
            conveyor.Feed(0);
            if (earnedLabel != null && statusLabel == null)
            {
                var plate = CrusherWindowLayout.NewRect("Intake counter", machine, new(39, 18));
                plate.anchoredPosition = new(-7, -13);
                var background = plate.gameObject.AddComponent<Image>();
                background.color = new Color32(20, 23, 37, 255);
                background.raycastTarget = false;
                statusLabel = CrusherWindowLayout.Label("Stones left", earnedLabel, plate,
                    Vector2.zero, new(36, 16), 11);
            }
        }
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
        DrillLanguage.Changed += RefreshLanguage;
        unprocessed = inventory.TotalRocks;
        coinPulse = 0;
        int pieces = 0;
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
            pieces += visuals[i];
        }
        // Even the largest loads finish feeding in 2.4 s. Every nonempty variant is represented.
        interval = Mathf.Min(emissionInterval, 2.4f / Mathf.Max(1, pieces));
        playing = inventory.TotalRocks > 0;
        walletTotal = economy.Progression.Balance;
        walletBefore = System.Math.Max(0, walletTotal - inventory.Coins);
        RefreshLanguage();
        if (playing) audioFeedback?.PlayCrusherStart();
        else Complete();
    }
    private void RefreshLanguage()
    {
        layout?.ShowRun(economy.Progression);
        if (bonusLabel != null)
            bonusLabel.text = economy.Progression.StarterGrantThisRun > 0
                ? DrillLanguage.Choose("СТАРТОВЫЙ БОНУС +", "STARTER BONUS +") + economy.Progression.StarterGrantThisRun
                : inventory.BonusCoins > 0
                ? DrillLanguage.Choose($"ПОРОДЫ {inventory.RockCoins}  +  БОНУСЫ {inventory.BonusCoins}",
                    $"ROCKS {inventory.RockCoins}  +  BONUS {inventory.BonusCoins}")
                : DrillLanguage.Choose($"ДОБЫТО КАМНЕЙ  {inventory.TotalRocks}", $"ROCKS MINED  {inventory.TotalRocks}");
        UpdateLabels();
    }
    private void OnDisable()
    {
        DrillLanguage.Changed -= RefreshLanguage;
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
        conveyor?.Feed(phase);
        coinPulse = Mathf.Max(0, coinPulse - deltaTime);
        if (earnedLabel != null) earnedLabel.rectTransform.localScale = Vector3.one * (1f + .06f * coinPulse / .12f);
        if (machine != null) machine.anchoredPosition = machineRest + new Vector2(Mathf.Round(Mathf.Sin(phase * 47f)) * .5f, Mathf.Round(Mathf.Sin(phase * 61f)) * .5f);
        if (activityLight != null) activityLight.color = (int)(phase * 8f) % 2 == 0 ? new Color32(99,199,77,255) : new Color32(36,91,47,255);
        emissionTime += deltaTime;
        // Bound work after a suspended browser tab; visual progress catches up over frames.
        for (int i = 0; i < 8 && emissionTime >= interval; i++)
        {
            emissionTime -= interval;
            if (!Emit()) break;
        }
        foreach (var particle in rocks) TickParticle(particle, deltaTime);
        foreach (var particle in coins) TickParticle(particle, deltaTime);
        bool pending = false;
        foreach (int amount in visuals) pending |= amount > 0;
        if (!pending && ActiveParticleCount == 0)
        {
            Complete();
            audioFeedback?.PlayCrusherFinish();
        }
        else if (labelsDirty) UpdateLabels();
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
            if (sprite == null || rocks.Length == 0) { unprocessed -= batch; AddDisplayed(value); return true; }
            Particle slot = rocks[nextRock++ % rocks.Length];
            if (slot.Active) Crush(slot);
            else ActiveParticleCount++;
            float x = (++emitted % 2 == 0 ? 1f : -1f) * 86;
            slot.Image.sprite = sprite; slot.Image.color = Color.white;
            slot.Start = new Vector2(x, 84f);
            // Stay inside the fixed pool even at the highest feed rate.
            slot.Duration = Mathf.Min(.6f, interval * Mathf.Max(1, rocks.Length - 2));
            slot.Stones = batch;
            slot.Spin = (emitted % 2 == 0 ? 1f : -1f) * (150f + emitted % 120);
            slot.Age = 0f; slot.Amount = value; slot.Active = true;
            slot.Rect.anchoredPosition = slot.Start; slot.Rect.localScale = Vector3.one;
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
            float t = Mathf.Clamp01(slot.Age / slot.Duration);
            float fall = Mathf.InverseLerp(.46f, 1, t);
            float x = Mathf.MoveTowards(slot.Start.x, 0f, 150 * t);
            slot.Rect.anchoredPosition = new Vector2(x, slot.Start.y - 56 * fall * fall);
            slot.Rect.localRotation = Quaternion.Euler(0, 0, slot.Age * slot.Spin);
            if (t >= 1f) { Crush(slot); Release(slot); }
        }
    }
    private void Crush(Particle rock)
    {
        unprocessed -= rock.Stones;
        labelsDirty = true;
        audioFeedback?.PlayCrusherBatch(rock.Amount > 0);
        if (rock.Amount >= 2 || emitted % 4 == 0) conveyor?.Feed(phase, true);
        if (rock.Amount <= 0) return;
        if (coins.Length == 0 || coinSprite == null) { AddDisplayed(rock.Amount); return; }
        Particle coin = coins[nextCoin++ % coins.Length];
        if (coin.Active) AddDisplayed(coin.Amount);
        else ActiveParticleCount++;
        coin.Active = true; coin.Amount = rock.Amount; coin.Age = 0;
        coin.Spin = (nextCoin % 3 - 1) * (rock.Amount >= 3 ? 9f : 4f);
        coin.Duration = Mathf.Min(.29f + nextCoin % 3 * .04f, interval * Mathf.Max(1, coins.Length - 2));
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
        labelsDirty = true;
        if (coinPulse <= 0 && amount > 0) coinPulse = .12f;
    }
    private void UpdateLabels()
    {
        labelsDirty = false;
        if (walletLabel != null) walletLabel.text = DrillLanguage.Choose("ВСЕГО ", "TOTAL ") + System.Math.Min(walletTotal, walletBefore > long.MaxValue - displayedCoins ? long.MaxValue : walletBefore + displayedCoins);
        if (earnedLabel != null) earnedLabel.text = "+ " + displayedCoins;
        if (statusLabel != null)
        {
            statusLabel.color = playing ? WorkstationPalette.Amber : new Color32(148, 236, 123, 255);
            statusLabel.text = playing ? unprocessed.ToString("D3") : DrillLanguage.Choose("ГОТОВО", "DONE");
        }
    }
    private void HideAll()
    {
        foreach (var slot in rocks) { slot.Active = false; slot.Image.gameObject.SetActive(false); }
        foreach (var slot in coins) { slot.Active = false; slot.Image.gameObject.SetActive(false); }
        ActiveParticleCount = 0;
        conveyor?.Feed(0);
        if (earnedLabel != null) earnedLabel.rectTransform.localScale = Vector3.one;
        if (machine != null) machine.anchoredPosition = machineRest;
        if (activityLight != null) activityLight.color = new Color32(99,199,77,255);
    }
    public void Complete()
    {
        if (inventory == null) return;
        playing = false; HideAll(); displayedCoins = inventory.Coins; UpdateLabels();
    }
}
