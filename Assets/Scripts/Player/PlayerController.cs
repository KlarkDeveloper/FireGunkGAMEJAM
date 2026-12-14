using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class PlayerController : MonoBehaviour //codigo main para poder controlar todo lo que es el JUGADOR desde un solo script (pausar camara, movimiento modificarlo, vida, morir o etc)
{
    [Header("Core")]
    public PlayerMovement Movement;
    public PlayerCamera Camera;
    public PlayerInteractor Interactor;

    [Header("Combat")]
    public WeaponController Weapon;

    [Header("Hands")]
    public HandView LeftHand;
    public HandView RightHand;

    [Header("Stats")]
    public PlayerHealth Health;
    public PlayerInventory Inventory;
       
}
