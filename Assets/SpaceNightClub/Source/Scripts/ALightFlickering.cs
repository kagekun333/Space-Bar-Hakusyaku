using System.Collections;
using System.Collections.Generic;
using UnityEngine;
namespace MyGameNamespace // Možeš promeniti ime u nešto smisleno za tvoj projekat
{

    public class ALightFlickering : MonoBehaviour
{
    [Range(0.05f, 5f)]
    public float flickeringSpeed = 0.05f;
    [Range(0f, 20f)]
    public float flickeringStrenght = 1f;

    [Space]
    private Light light2;


    private void Awake()
    {
        light2   = this.gameObject.GetComponent<Light>();
        StartCoroutine(flickeringCoroutine());
    }


    IEnumerator flickeringCoroutine()
    {
        while (true)
        {
            if (flickeringSpeed <= 0)
                flickeringSpeed = 0.05f;
            light2.intensity = Random.Range(0, flickeringStrenght);
            yield return new WaitForSeconds(Time.deltaTime / flickeringSpeed);
        }

    }

}
}