using System.Collections;
using System.Collections.Generic;
using UnityEngine;

public class TwoCamerasConect : MonoBehaviour //este codigo solo sirve para hacer que la camara secundaria siga a la principal
{
    [Header("OriginalCamera")]
    public Transform originalCameraTransform;
    public Camera originalCamera;

    [Header("HANDCamera")]
    public Transform handCameraTransform; //Camara secundaria
    public Camera handCamera;

    void Update()
    {
        //handCameraTransform.position = originalCameraTransform.position;    
        handCameraTransform.rotation = originalCameraTransform.rotation;    
        //handCameraTransform.localScale = originalCameraTransform.localScale;

        handCamera.fieldOfView = originalCamera.fieldOfView;
    }
}
