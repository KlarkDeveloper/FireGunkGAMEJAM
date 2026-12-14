
using UnityEngine;

public class ButtonsFunction : MonoBehaviour
{
    public LevelLoader LevelLoader;

    public GameObject settingsMenu;
    public GameObject creditsMenu;
    public GameObject mainMenu;


    public void Functions(string BUTTON)
    {
        switch (BUTTON)
        {
            case "Play":
                LevelLoader.LoadNextScene("LEVEL1");
                break;


            case "Settings":

                LevelLoader.ActivateMenuWithTransition(
                    settingsMenu,
                    creditsMenu,
                    mainMenu
                );

                break;


            case "Credits":
                creditsMenu.SetActive(true);
                settingsMenu.SetActive(false);
                break;


            case "MainMenu":

                LevelLoader.ActivateMenuWithTransition(
                    mainMenu,
                    creditsMenu,
                    settingsMenu
                );

                break;

            case "CreditsToMainMenu":
                creditsMenu.SetActive(false);
                break;


            case "Exit":

                Application.Quit();

                Debug.Log("Saliste waoo omg");

                break;


            default:

                Debug.LogWarning("Acción no reconocida: " + BUTTON);

                break;
        }
    }
}
