using DG.Tweening;
using System;
using Unity.Collections;
using UnityEngine;
using UnityEngine.ProBuilder;

public class RangedBaseItem : BasicBaseItem
{


    [Header("Ranged Settings")]
    public Vector3 MussleOffset;
    public Projectile projectile;
    
    [Min(1)]
    public int AmmoAmount = 3;

    [Min(0f)]
    public float shotCooldown = 1f;

    private float nextShotTime;

    protected bool TryBeginShot()
    {
        if (!IsBeingHeld || player == null ||
            AmmoAmount <= 0 || Time.time < nextShotTime)
        {
            return false;
        }

        nextShotTime = Time.time + shotCooldown;
        AmmoAmount--;
        return true;
    }

    public override void UseItem(Vector3 origin, Vector3 rotation)
    {
        if (projectile == null || !TryBeginShot())
            return;

        Projectile instantiatedProjectile = Instantiate(
            projectile,
            origin,
            Quaternion.LookRotation(rotation, Vector3.up),
            transform);

        instantiatedProjectile.playerOwner = player.gameObject;
        instantiatedProjectile.transform.SetParent(null, true);

        player.animationController.PlayAttackAnimation();

        FinishShot();
    }
    
    protected override void OnCollision(Collision collision)
    {
        if (collision.collider.gameObject.layer == 0)
        {

            SetAllColliderExclusions(collider, 15 << 6);//Collider cant interact players when not being thrown (can be changed if funny)
        } else if (collision.collider.gameObject.layer >= 6 && collision.collider.gameObject.layer <= 9 && isBeingThrown)
        {
            Shove.ApplyShoveHit(collision.collider.gameObject, transform.position, rb.linearVelocity);
        }
        isBeingThrown = false;
        if (AmmoAmount <= 0)
        {
            //base.DestroyItem();
        }
    }
    
    protected void FinishShot()
    {
        if (AmmoAmount <= 0)
            DestroyItem();
    }

}
