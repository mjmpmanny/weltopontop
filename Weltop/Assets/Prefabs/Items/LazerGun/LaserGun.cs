using Unity.VisualScripting;
using UnityEngine;

public class LazerGun : RangedBaseItem
{
    
    [Header("Laser Settings")]
    [Min(0.01f)]
    public float range = 1000f;

    [Min(0f)]
    public float aimRadius = 0.3f;

    [Min(0f)]
    public float hitStrengthMultiplier = 2f;
    
    public override void UseItem(Vector3 origin, Vector3 forward)
    {
        if (projectile == null || !TryBeginShot())
            return;

        forward.Normalize();

        int playerLayers = 15 << 6;
        int ownPlayerLayer = 1 << player.gameObject.layer;
        int hitMask = (playerLayers & ~ownPlayerLayer) | (1 << 0);

        RaycastHit hit;
        bool foundHit;

        if (aimRadius > 0f)
        {
            foundHit = Physics.SphereCast(
                origin,
                aimRadius,
                forward,
                out hit,
                range,
                hitMask,
                QueryTriggerInteraction.Ignore);
        }
        else
        {
            foundHit = Physics.Raycast(
                origin,
                forward,
                out hit,
                range,
                hitMask,
                QueryTriggerInteraction.Ignore);
        }

        Vector3 endpoint = foundHit
            ? hit.point
            : origin + forward * range;

        Vector3 muzzlePosition =
            transform.position + transform.rotation * MussleOffset;

        UseVisual(muzzlePosition, forward, endpoint);

        if (fakeItem != null)
            fakeItem.UseVisual(muzzlePosition, forward, endpoint);

        if (foundHit)
            CheckIfHitPlayer(hit, forward);


        player.animationController.PlayAttackAnimation();

        FinishShot();
    }

    public void CheckIfHitPlayer(RaycastHit hit, Vector3 direction)
    {
        int targetLayer = hit.collider.gameObject.layer;

        if (targetLayer >= 6 && targetLayer <= 9)
        {
            Shove.ApplyShoveHit(
                hit.collider.gameObject,
                hit.point,
                direction,
                hitStrengthMultiplier);
        }
    }

    public override void UseVisual(Vector3 origin, Vector3 forward, Vector3 endpoint)
    {

        Vector3 norigin = MussleOffset;
        Projectile instantiatedProjectile = Instantiate(projectile, norigin, Quaternion.LookRotation(forward, Vector3.up), transform);
        instantiatedProjectile.transform.localPosition = norigin;
        instantiatedProjectile.gameObject.layer = gameObject.layer;
        if (instantiatedProjectile is HitscanProjectile)
        {
            ((HitscanProjectile)instantiatedProjectile).HitPosition = endpoint;
        }
        
        instantiatedProjectile.transform.SetParent(null, true);

    }
}
