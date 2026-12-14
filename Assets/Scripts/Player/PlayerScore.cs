using System.Collections;
using System.Collections.Generic;
using TMPro;
using UnityEngine;

public class PlayerScore : MonoBehaviour
{
    public int ActualScore; //score actual ya sumada y todo eso
    public TextMeshProUGUI text;

    // Start is called before the first frame update
    void Start()
    {
        text.text = "" + ActualScore;
    }

    // Update is called once per frame
    void Update()
    {
        
    }

    public void EnemyKilled()
    {
        int scoreToAdd = 1;


        ActualScore += scoreToAdd;
        text.text = "" + ActualScore;
    }
}
