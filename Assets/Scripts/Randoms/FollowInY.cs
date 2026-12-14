using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class FollowInY : MonoBehaviour
{
    public Transform player;

    void LateUpdate()
    {
        Vector3 posicion = transform.position;
        posicion.y = player.position.y;
        transform.position = posicion;
    }
}
