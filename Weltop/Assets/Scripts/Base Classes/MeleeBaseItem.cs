using DG.Tweening;
using System;
using UnityEngine;


[RequireComponent(typeof(Rigidbody))]
public class MeleeBaseItem : BasicBaseItem
{
    [SerializeField] protected Transform swingVisual;
    protected Sequence swingSequence;
    protected Quaternion swingRestRotation;

    [Header("Melee Settings")]
    [Tooltip("The cooldown inbetween swings")]
    public float swingCooldown;
    protected float swingCooldownTimer;
    [Tooltip("The force applyed to the player when hit")]
    public float hitForce;


    private void Update()
    {
        swingCooldownTimer -= Time.deltaTime;
    }
    public override void UseItem(Vector3 origin, Vector3 rotation)
    {

        if (swingVisual == null || swingCooldownTimer >0)
            return;

        if (swingSequence != null && swingSequence.IsActive())
        {
            swingSequence.Kill();
            swingVisual.localRotation = swingRestRotation;
        }

        swingRestRotation = swingVisual.localRotation;
        Quaternion swingRotation =
            swingRestRotation * Quaternion.Euler(90f, 0, 0f);

        swingSequence = DOTween.Sequence()
            .Append(swingVisual.DOLocalRotateQuaternion(swingRotation, 0.09f))
            .Append(swingVisual.DOLocalRotateQuaternion(swingRestRotation, 0.16f))
            .SetLink(gameObject);

        player.animationController.PlayAttackAnimation();
        GameObject target = FindPlayerToTarget(2, origin, rotation);
        if (target != null)
        {
            float strengthMultiplier =
                GlobalParameters.ShovePower > 0f
                    ? hitForce / GlobalParameters.ShovePower
                    : 1f;

            Shove.ApplyShoveHit(
                target,
                player.transform.position,
                rotation,
                strengthMultiplier);
        }

        swingCooldownTimer = swingCooldown;
    }

    private GameObject FindPlayerToTarget(
        int raycastDistance,
        Vector3 origin,
        Vector3 forward)
    {
        int playerLayers = 15 << 6;
        int ownPlayerLayer = 1 << player.gameObject.layer;

        int hitMask = (playerLayers & ~ownPlayerLayer) | (1 << 0);

        if (Physics.Raycast(
                origin,
                forward,
                out RaycastHit hit,
                raycastDistance,
                hitMask,
                QueryTriggerInteraction.Ignore))
        {
            return hit.collider.gameObject;
        }

        return null;
    }

}
