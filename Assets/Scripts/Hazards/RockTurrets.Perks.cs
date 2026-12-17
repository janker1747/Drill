using UnityEngine;
using FeedbackArt = RunItemFeedback.Art;

public sealed partial class RockTurrets
{
    private struct PerkBurst
    {
        public SpriteRenderer View;
        public FeedbackArt Art;
        public Vector2 Origin;
        public float Seconds;
    }

    private const float PerkDuration = .48f;
    private readonly PerkBurst[] perkBursts = new PerkBurst[6];
    private int nextPerk;

    private void GrantPerk(Kind type, Vector2Int hitCell)
    {
        Vector3 position = grid.WorldAt(hitCell);
        FeedbackArt art;
        switch (type)
        {
            case Kind.Beacon:
                // Invert the signal rather than accelerating the pursuer.
                if (roller == null || !roller.StopFor(1f)) player.RecoverMoves(1);
                art = FeedbackArt.Signal;
                break;
            case Kind.Rifle:
                if (ammo < int.MaxValue) ammo++;
                player.ObserveDiary(DiaryEntryId.SpareRound);
                art = FeedbackArt.Charge;
                break;
            case Kind.Slime:
                statuses?.GrantSlimeImmunity(3f);
                rewards?.ApplyEffect(RockEffectKind.Puddle, position, Vector2Int.zero);
                art = FeedbackArt.Cooling;
                break;
            case Kind.Compressor:
                rewards?.ApplyEffect(RockEffectKind.Speed, position, Vector2Int.zero);
                rewards?.GiveFreeSteps(2);
                art = FeedbackArt.Thrust;
                break;
            case Kind.Arc:
                grid.PlayGroundPulse(position);
                int hits = 0;
                foreach (var direction in Directions)
                {
                    var cell = hitCell + direction;
                    // Skip reserved, assisted, mined and occupied cells. The discharge
                    // cannot trigger another turret or feed a direct drilling streak.
                    if (!grid.IsEncounterRock(cell) || grid.IsEncounterReserved(cell) || grid.ExitIsSealed(cell) ||
                        GuardedPrize(cell) || destroyed.Contains(cell) || Occupies(cell)) continue;
                    var target = grid.WorldAt(cell);
                    if (mines != null && mines.HasMine(target)) continue;
                    if (grid.HitRockAt(target, 2, true, direction).HadRock) hits++;
                }
                if (hits == 0) rewards?.GiveFreeSteps(1);
                art = FeedbackArt.Strike;
                break;
            case Kind.Barricade:
                rewards?.ApplyEffect(RockEffectKind.Shield, position, Vector2Int.zero);
                art = FeedbackArt.Guard;
                break;
            default: return;
        }
        ref var effect = ref perkBursts[nextPerk];
        nextPerk = (nextPerk + 1) % perkBursts.Length;
        if (effect.View == null) effect.View = MakeSprite("Recovered turret module", 92);
        effect.View.enabled = false;
        effect.Origin = position;
        effect.Art = art;
        effect.Seconds = PerkDuration;
    }

    private void ClearPerkBursts()
    {
        for (int i = 0; i < perkBursts.Length; i++)
        {
            perkBursts[i].Seconds = 0f;
            if (perkBursts[i].View != null) perkBursts[i].View.enabled = false;
        }
    }

    private void RenderPerkBursts(float deltaTime)
    {
        for (int i = 0; i < perkBursts.Length; i++)
        {
            ref var effect = ref perkBursts[i];
            if (effect.Seconds <= 0f) continue;
            effect.Seconds -= deltaTime;
            float t = Mathf.Clamp01(1f - effect.Seconds / PerkDuration);
            Sprite frame = RunItemFeedback.Frame(effect.Art, t);
            if (effect.Seconds <= 0f || frame == null)
            {
                effect.View.enabled = false;
                continue;
            }
            Vector2 point = Vector2.Lerp(effect.Origin, currentPlayer, t * t);
            point.y += Mathf.Sin(t * Mathf.PI) * CellWidth * .78f;
            DrawSprite(effect.View, frame, point, Vector2.one * (CellWidth * .73f), Color.white);
        }
    }
}
