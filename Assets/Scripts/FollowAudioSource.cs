using UnityEngine;

public class FollowAudioSource : MonoBehaviour
{
    public Transform Target;

    void LateUpdate()
    {       
        if (Target != null)
            transform.position = Target.position;
    }
}
