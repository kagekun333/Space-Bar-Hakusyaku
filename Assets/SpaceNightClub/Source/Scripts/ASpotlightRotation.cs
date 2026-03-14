using UnityEngine;
namespace MyGameNamespace // Možeš promeniti ime u nešto smisleno za tvoj projekat
{

    public class ASpotlightRotation : MonoBehaviour
{
    // Brzina rotacije u stepenima po sekundi
    public float rotationSpeed = 30f;

    // Ograničenja rotacije u stepenima u odnosu na početnu rotaciju
    private float minRotationHorizontal;
    private float maxRotationHorizontal;

    private float currentRotationHorizontal;
    private bool rotatingClockwise = true;

    private float initialRotationVertical;

    void Start()
    {
        // Zapamti početnu vertikalnu rotaciju (X os)
        initialRotationVertical = transform.localRotation.eulerAngles.x;

        // Postavi početnu horizontalnu rotaciju (Y os)
        currentRotationHorizontal = transform.localRotation.eulerAngles.y;

        // Postavi granice za horizontalnu rotaciju
        minRotationHorizontal = currentRotationHorizontal - 30f;
        maxRotationHorizontal = currentRotationHorizontal + 30f;
    }

    void Update()
    {
        // Horizontalna rotacija (oko Y ose)
        float directionHorizontal = rotatingClockwise ? 1f : -1f;
        currentRotationHorizontal += directionHorizontal * rotationSpeed * Time.deltaTime;

        // Ako horizontalna rotacija pređe granicu, promeni smjer rotacije
        if (currentRotationHorizontal >= maxRotationHorizontal || currentRotationHorizontal <= minRotationHorizontal)
        {
            rotatingClockwise = !rotatingClockwise;
        }

        // Primeni rotaciju na ceo prefab, samo horizontalno rotiraj (oko Y ose)
        transform.localRotation = Quaternion.Euler(initialRotationVertical, currentRotationHorizontal, 0f);
    }
}
}