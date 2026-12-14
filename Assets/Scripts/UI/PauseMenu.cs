using UnityEngine;

public class PauseMenu : MonoBehaviour
{
    public LevelLoader LevelLoader;


    public GameObject menuPause;
    public GameObject upgradeMenu;
    public PlayerController controller;

    private void Update()
    {
        if (Input.GetKeyDown(KeyCode.Escape) && controller.Health.currentHealth >= 0 && !upgradeMenu.activeSelf)
        {
            bool isPaused = !menuPause.activeSelf;
            menuPause.SetActive(isPaused);
            Time.timeScale = isPaused ? 0f : 1f;

            SetCursorState(isPaused);

            controller.Camera.enabled = !isPaused;
            controller.Weapon.enabled = !isPaused;
        }

        if (controller.Health.currentHealth <= 0)
        {
            menuPause.SetActive(false);
            Time.timeScale = 1;
        }
    }

    private void SetCursorState(bool paused)
    {
        Cursor.lockState = paused ? CursorLockMode.None : CursorLockMode.Locked;
        Cursor.visible = paused;
    }


    public void ButtonsFunctions(string buttons)
    {
        switch(buttons)
        {
            case "Continue":
                Time.timeScale = 1;

                Cursor.lockState = CursorLockMode.Locked;
                Cursor.visible = false;
                menuPause.SetActive(false);
                controller.Camera.enabled = true;
                controller.Weapon.enabled = true;              
                break;

            case "GoToMenu":
                LevelLoader.LoadNextScene("Menu");
                break;
        }
    }

}
