using UnityEngine;
namespace MyGameNamespace // Možeš promeniti ime u nešto smisleno za tvoj projekat
{
    public class ADiscoClubRotator : MonoBehaviour
{
    // Brzina rotacije u stepenima po sekundi
    public float rotationSpeed = 30f;

    void Update()
    {
        // Rotiraj objekat oko Y ose (horizontalno)
        transform.Rotate(0f, rotationSpeed * Time.deltaTime, 0f);
    }
}
}