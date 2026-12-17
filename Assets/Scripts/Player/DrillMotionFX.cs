using UnityEngine;

/// <summary>Suspension on the chassis and pilot only. Never moves the grid anchor or touches the track animation.</summary>
[DisallowMultipleComponent, DefaultExecutionOrder(110)]
public sealed class DrillMotionFX : MonoBehaviour
{
    private PlayerSystem player;
    private PlayerMovement movement;
    private Transform body, face, bit;
    private SpriteRenderer shell;
    private Vector3 seat, cabin, chassisScale, bitScale;
    private readonly SpriteRenderer[] jets = new SpriteRenderer[2];
    private readonly SpriteRenderer[] vents = new SpriteRenderer[6];
    private float recoilAge = 1f, kick, throttle;
    private bool posed;

    private void Awake()
    {
        player = GetComponent<PlayerSystem>();
        movement = GetComponent<PlayerMovement>();
        body = transform.Find("body");
        face = transform.Find("Face");
        bit = transform.Find("Drill");
        if (body == null || movement == null || player == null || !body.TryGetComponent(out shell))
        {
            enabled = false; // Standalone player fixtures can run without the sprite rig.
            return;
        }
        cabin = body.localPosition;
        chassisScale = body.localScale;
        if (face != null) seat = face.localPosition;
        if (bit != null) bitScale = bit.localScale;
        for (int i = 0; i < 2; i++)
        {
            int sign = i == 0 ? -1 : 1;
            jets[i] = Make("Drill exhaust", new Vector3(.92f * sign, 1.03f, .01f), -1);
            for (int bar = 0; bar < 3; bar++)
            {
                var vent = Make("Heat vent", new Vector3(1.17f * sign, .12f + bar * .21f, -.02f), 2);
                vent.transform.localScale = new Vector3(.205f, .112f, 1f);
                vent.sprite = DrillPixelArt.Bar;
                vents[i * 3 + bar] = vent;
            }
        }
    }

    private SpriteRenderer Make(string label, Vector3 at, int order)
    {
        var view = new GameObject(label, typeof(SpriteRenderer)).GetComponent<SpriteRenderer>();
        view.transform.SetParent(transform, false);
        view.transform.localPosition = at;
        view.sortingLayerID = shell.sortingLayerID;
        view.sortingOrder = shell.sortingOrder + order;
        view.enabled = false;
        return view;
    }

    private void OnEnable()
    {
        if (movement != null) movement.StepStarted += Strike;
    }

    private void Strike(bool hit)
    {
        if (!hit || !player.IsPlaying || player.IsHubLaunching) return;
        // A stopped step hits a hard face. Let the pilot lag behind the cab on the rebound.
        kick = movement.PredictionDirection == Vector2Int.zero ? 1f : .63f;
        recoilAge = 0;
        throttle = 1f;
    }

    private void LateUpdate()
    {
        if (!player.IsPlaying || player.IsDead || player.IsHubLaunching || !shell.enabled || shell.forceRenderingOff)
        {
            if (posed) Rest();
            return;
        }
        float dt = Time.deltaTime;
        if (dt <= 0f || player.PursuitStatus != null && player.PursuitStatus.IsFrozen) return;
        bool boost = player.IsOverdriving;
        float heat = boost ? 1f : Mathf.Clamp01(player.DrillHeat);
        if (recoilAge > .2f && heat <= 0 && throttle <= 0)
        {
            if (posed) Rest();
            return;
        }
        posed = true;
        float pulse = recoilAge < .2f ? kick * Mathf.Cos(recoilAge * 49f) * Mathf.Exp(-recoilAge * 20f) : 0f;
        float rattle = heat * throttle * Mathf.Sin(Time.time * 78f) * .028f;
        body.localPosition = cabin + new Vector3(rattle, pulse * .155f, 0);
        body.localScale = Vector3.Scale(chassisScale, new Vector3(1f + .055f * pulse, 1f - .105f * pulse, 1f));
        if (face != null) face.localPosition = seat + new Vector3(rattle, pulse * .092f, 0);
        // PlayerAnimation controls tip position and the Animator owns the sprite.
        if (bit != null) bit.localScale = Vector3.Scale(bitScale,
            new Vector3(1f + .045f * pulse, 1f - .13f * pulse + .06f * heat * throttle, 1f));
        recoilAge += dt;
        throttle = Mathf.MoveTowards(throttle, 0f, dt * 2.8f);
        int bars = heat >= .8f ? 3 : heat >= .5f ? 2 : heat >= .2f ? 1 : 0;
        for (int i = 0; i < vents.Length; i++)
        {
            int index = i % 3;
            var vent = vents[i];
            vent.enabled = index < bars;
            if (vent.enabled) vent.color = boost ? new Color32(160, 253, 255, 255)
                : index == 0 ? new Color32(255, 225, 125, 255)
                : index == 1 ? new Color32(255, 151, 37, 255) : new Color32(255, 78, 35, 255);
        }
        for (int i = 0; i < jets.Length; i++)
        {
            var jet = jets[i];
            jet.enabled = !movement.IsDashing && (boost || heat >= .42f && throttle > .05f);
            if (!jet.enabled) continue;
            int frame = Mathf.FloorToInt(Time.time * 19f) + i;
            jet.sprite = DrillPixelArt.Flame(boost, frame);
            jet.flipX = (frame & 2) != 0;
            float length = boost ? 1.32f + .38f * throttle : (.3f + .84f * heat) * throttle;
            jet.transform.localScale = new Vector3(boost ? .73f : .39f + heat * .16f, length * .5f, 1f);
        }
    }

    private void Rest()
    {
        if (body != null) { body.localPosition = cabin; body.localScale = chassisScale; }
        if (face != null) face.localPosition = seat;
        if (bit != null) bit.localScale = bitScale;
        foreach (var vent in vents) if (vent != null) vent.enabled = false;
        foreach (var jet in jets) if (jet != null) jet.enabled = false;
        recoilAge = 1f;
        throttle = 0;
        posed = false;
    }

    private void OnDisable()
    {
        if (movement != null) movement.StepStarted -= Strike;
        if (posed) Rest();
    }
}
