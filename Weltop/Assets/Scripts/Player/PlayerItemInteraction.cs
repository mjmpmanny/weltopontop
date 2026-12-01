using System.Collections.Generic;
using Unity.Cinemachine;
using Unity.VisualScripting;
using UnityEngine;
using UnityEngine.InputSystem;
using static UnityEngine.InputSystem.InputAction;

[RequireComponent(typeof(PlayerController), typeof(PlayerInput))]
public class PlayerItemInteraction : MonoBehaviour
{
    [SerializeField] private float pickupRange = 2.5f;
    public GameObject RightHand;
    private Game game;
    private PlayerController player;
    private PlayerStats stats;
    private InputAction interact;
    private InputAction Attack;
    private PlayerAnimationController playerAnimationController;
    private Camera Cam;
    private I_Item heldItem;
    public bool IsHoldingItem => heldItem != null && heldItem.IsBeginHeldBy(player);
    
    private int lastItemAttackFrame = -1;

    public bool UsedItemThisFrame => lastItemAttackFrame == Time.frameCount;

    public void MarkItemAttackUsed()
    {
        lastItemAttackFrame = Time.frameCount;
    }

    private void Start()
    {
        game = FindAnyObjectByType<Game>();
        player = GetComponent<PlayerController>();
        stats = GetComponent<PlayerStats>();
        interact = GetComponent<PlayerInput>().actions["Interact"];
        Attack = GetComponent<PlayerInput>().actions["Attack"];
        Cam = transform.parent.GetComponentInChildren<Camera>();
        playerAnimationController = transform.root.GetComponentInChildren<PlayerAnimationController>();
    }

    private void Update()
    {
        if (game == null || !game.gameIsActive ||
            game.currentRoundState != Game.RoundState.Parkour ||
            Time.timeScale == 0f || !player.canMove ||
            (stats != null && stats.IsDead))
            return;

        if (interact.WasPressedThisFrame())
        {
            if (heldItem != null)
            {
                ThrowItem();
                return;
            }
            Interact(new CallbackContext());
        }
        if (Attack.WasPressedThisFrame() && IsHoldingItem)
        {
            UseItem();
        }
    }
    
    public void Interact(CallbackContext ctx)
    {
        I_Interactable nearest = null;
        float nearestDistanceSquared = pickupRange * pickupRange;

        Collider[] colliders = Physics.OverlapSphere(
            transform.position,
            pickupRange,
            1 << 16,
            QueryTriggerInteraction.Ignore);

        foreach (Collider col in colliders)
        {
            I_Interactable candidate = col.GetComponentInParent<I_Interactable>();

            if (candidate == null || !candidate.CanBeInteractedWith())
                continue;

            float distanceSquared =
                (transform.position - candidate.GetPosition()).sqrMagnitude;

            if (distanceSquared >= nearestDistanceSquared)
                continue;

            nearest = candidate;
            nearestDistanceSquared = distanceSquared;
        }

        if (nearest != null)
            nearest.Interact(this);
    }

    public void PickupItem(I_Item item)
    {
        item.EquipItem(player,Cam.gameObject,RightHand);
        heldItem = item;
        playerAnimationController.SetAnimationStyle(heldItem.GetAnimationSet());
    }

    

    public void DropHeldItem(bool discardIfNoGround = false)
    {

        if (!IsHoldingItem)
            return;

        I_Item item = heldItem;
        Vector3 dropPosition =
            player.LastSolidGround + Vector3.up * 0.5f;

        ClearHeldItem(item);
        item.DropItem(dropPosition);

    }

    public void ThrowItem()
    {
        if (IsHoldingItem)
        {
            heldItem.ThrowItem(Cam.transform.position, Cam.transform.forward);
            heldItem = null;
            playerAnimationController.SetAnimationStyle(0);
        }
    }

    public void UseItem()
    {
        if (!IsHoldingItem)
            return;

        MarkItemAttackUsed();
        heldItem.UseItem(Cam.transform.position, Cam.transform.forward);
    }
    
    public void ClearHeldItem(I_Item item)
    {
        if (!ReferenceEquals(heldItem, item))
            return;

        heldItem = null;

        if (playerAnimationController != null)
            playerAnimationController.SetAnimationStyle(0);
    }
    
}