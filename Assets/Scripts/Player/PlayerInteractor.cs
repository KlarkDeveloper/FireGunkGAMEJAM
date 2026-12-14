using UnityEngine;

public class PlayerInteractor : MonoBehaviour
{
    public Transform playerCamera;
    public float interactDistance = 3f;
    public LayerMask interactableLayers = ~0;
    public KeyCode interactKey = KeyCode.E;

    void Update()
    {
        if (!Input.GetKeyDown(interactKey)) return;

        if (Physics.Raycast(playerCamera.position, playerCamera.forward, out RaycastHit hit,
                             interactDistance, interactableLayers))
        {
            
        }
    }
}
