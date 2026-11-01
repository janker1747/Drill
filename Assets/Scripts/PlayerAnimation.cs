using UnityEngine;

/// <summary>Drives the existing sheet-based track and drill animators from actual steps.</summary>
[DisallowMultipleComponent, RequireComponent(typeof(PlayerMovement))]
public sealed class PlayerAnimation : MonoBehaviour
{
    [SerializeField] private PlayerMovement movement;
    [SerializeField] private PlayerSystem playerSystem;
    [SerializeField] private Animator leftTrack;
    [SerializeField] private Animator rightTrack;
    [SerializeField] private Animator drill;
    [SerializeField, Min(0f), Tooltip("Brief coast after a step so very fast moves still show the sprite cycle.")]
    private float coastTime = 0.14f;
    [SerializeField, Min(0.1f)] private float dashAnimationSpeed = 1.75f;

    private static readonly int MovingId = Animator.StringToHash("isMove");
    private float tracksUntil = float.NegativeInfinity;
    private float drillUntil = float.NegativeInfinity;
    private HubController hub;
    private Vector3 drillOrigin;
    private float stepVisualStarted=float.NegativeInfinity;

    private void Awake()
    {
        if (movement == null) movement = GetComponent<PlayerMovement>();
        if (playerSystem == null) playerSystem = GetComponent<PlayerSystem>();
        hub = GetComponent<HubController>();
        if (leftTrack == null) leftTrack = FindAnimator("LeftWheel");
        if (rightTrack == null) rightTrack = FindAnimator("RightWheel");
        if (drill == null) drill = FindAnimator("Drill");
        if(drill!=null)drillOrigin=drill.transform.localPosition;
    }

    private Animator FindAnimator(string childName)
    {
        Transform child = transform.Find(childName);
        return child != null ? child.GetComponent<Animator>() : null;
    }

    private void OnEnable()
    {
        if (movement != null) movement.StepStarted += OnStepStarted;
        if (playerSystem != null) playerSystem.Died += StopAnimations;
        StopAnimations();
    }

    private void OnDisable()
    {
        if (movement != null) movement.StepStarted -= OnStepStarted;
        if (playerSystem != null) playerSystem.Died -= StopAnimations;
        StopAnimations();
    }

    private void OnStepStarted(bool hitRock)
    {
        stepVisualStarted=Time.time;
        tracksUntil = Time.time + coastTime;
        if (hitRock) drillUntil = Time.time + coastTime;
        RefreshAnimations();
    }

    private void LateUpdate()
    {
        RefreshAnimations();
        if(drill==null||movement==null||playerSystem!=null&&playerSystem.IsDead)return;
        float age=Time.time-stepVisualStarted;
        bool boosting=hub!=null&&hub.IsReactiveBoosting;
        float pulse=boosting?Mathf.Sin(Time.time*24f)*.025f:age>=0&&age<.22f?Mathf.Sin(age*22f)*Mathf.Exp(-age*9f)*.06f:0;
        drill.transform.localPosition=drillOrigin+Vector3.down*pulse;
    }

    private void RefreshAnimations()
    {
        if (movement == null || !movement.isActiveAndEnabled ||
            (playerSystem != null && playerSystem.IsDead))
        {
            StopAnimations();
            return;
        }
        if (movement.IsMoving) tracksUntil = Time.time + coastTime;
        if(playerSystem!=null&&playerSystem.PursuitStatus!=null&&playerSystem.PursuitStatus.IsFrozen)
        {
            SetAnimation(leftTrack,movement.IsMoving,0);SetAnimation(rightTrack,movement.IsMoving,0);SetAnimation(drill,movement.IsDrilling,0);return;
        }
        if(hub!=null&&hub.IsReactiveBoosting)
        {
            SetAnimation(leftTrack,true,dashAnimationSpeed);
            SetAnimation(rightTrack,true,dashAnimationSpeed);
            SetAnimation(drill,true,dashAnimationSpeed);
            return;
        }
        if (movement.IsDrilling) drillUntil = Time.time + coastTime;
        float speed = playerSystem != null ? Mathf.Clamp(playerSystem.MovementSpeed / 10f, 1f, 2f) : 1f;
        if (movement.IsDashing) speed = Mathf.Max(speed, dashAnimationSpeed);
        SetAnimation(leftTrack, movement.IsMoving || Time.time < tracksUntil, speed);
        SetAnimation(rightTrack, movement.IsMoving || Time.time < tracksUntil, speed);
        SetAnimation(drill, movement.IsDrilling || Time.time < drillUntil, speed);
    }

    private static void SetAnimation(Animator animator, bool active, float speed)
    {
        if (animator == null || animator.runtimeAnimatorController == null) return;
        animator.SetBool(MovingId, active);
        animator.speed = speed;
    }

    private void StopAnimations()
    {
        tracksUntil = drillUntil = float.NegativeInfinity;
        stepVisualStarted=float.NegativeInfinity;if(drill!=null)drill.transform.localPosition=drillOrigin;
        SetAnimation(leftTrack, false, 1f);
        SetAnimation(rightTrack, false, 1f);
        SetAnimation(drill, false, 1f);
    }

    private void OnValidate()
    {
        coastTime = Mathf.Max(0f, coastTime);
        dashAnimationSpeed = Mathf.Max(0.1f, dashAnimationSpeed);
    }
}
