using UnityEngine;

public class DeathZone : MonoBehaviour
{
    public Transform respawnPoint;
    public string playerTag = "Player";
    public string grabbableLayerName = "Grabbable";

    void OnTriggerEnter(Collider other)
    {        
        if (other.CompareTag(playerTag))
        {
            Rigidbody rb = other.attachedRigidbody;
            if (rb != null) rb.velocity = Vector3.zero;

            other.transform.position = respawnPoint.position;
            return;
        }

        int grabbableLayer = LayerMask.NameToLayer(grabbableLayerName);

        if (other.gameObject.layer == grabbableLayer)
        {
            GameObject objetoRaiz = other.transform.root.gameObject;

            Destroy(objetoRaiz);
        }
    }
}
