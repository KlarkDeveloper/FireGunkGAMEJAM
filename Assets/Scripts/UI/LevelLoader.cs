using System.Collections;
using UnityEngine;
using UnityEngine.SceneManagement;

public class LevelLoader : MonoBehaviour
{
    [Header("Transition References")]
    public Animator animatorTransition;

    [Header("Transition Settings")]
    public float transitionTime = 1f;
    public float blackScreenDuration = 0.5f;

    private bool isTransitioning;


    // ==========================================
    // SCENE TRANSITION
    // ==========================================

    public void LoadNextScene(string scene)
    {
        if (isTransitioning)
            return;

        StartCoroutine(LoadLevel(scene));
    }

    private IEnumerator LoadLevel(string scene)
    {
        isTransitioning = true;

        // 1. Fade into black.
        animatorTransition.ResetTrigger("End");
        animatorTransition.SetTrigger("Start");

        yield return new WaitForSecondsRealtime(transitionTime);

        // 2. Restore time before loading so the new scene doesn't start paused.
        Time.timeScale = 1f;

        // 3. Load the scene.
        AsyncOperation operation = SceneManager.LoadSceneAsync(scene);
        yield return operation;

        isTransitioning = false;
    }


    // ==========================================
    // MENU TRANSITION
    // ==========================================

    public void ActivateMenuWithTransition(
        GameObject menuToActivate,
        params GameObject[] menusToDeactivate
    )
    {
        if (isTransitioning || menuToActivate == null)
            return;

        StartCoroutine(
            TransitionMenu(menuToActivate, menusToDeactivate)
        );
    }

    private IEnumerator TransitionMenu(
        GameObject menuToActivate,
        GameObject[] menusToDeactivate
    )
    {
        isTransitioning = true;

        // 1. Fade into black.
        animatorTransition.ResetTrigger("End");
        animatorTransition.SetTrigger("Start");

        yield return new WaitForSecondsRealtime(transitionTime);

        // 2. Deactivate all specified menus.
        foreach (GameObject menu in menusToDeactivate)
        {
            if (menu != null)
                menu.SetActive(false);
        }

        // 3. Activate the requested menu.
        menuToActivate.SetActive(true);

        // 4. Keep the screen black.
        yield return new WaitForSecondsRealtime(blackScreenDuration);

        // 5. Fade out.
        animatorTransition.ResetTrigger("Start");
        animatorTransition.SetTrigger("End");

        yield return new WaitForSecondsRealtime(transitionTime);

        // 6. Finish.
        isTransitioning = false;
    }
}
