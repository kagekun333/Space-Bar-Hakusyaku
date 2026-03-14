using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UI;
namespace MyGameNamespace // Možeš promeniti ime u nešto smisleno za tvoj projekat
{

    public class ARotationLoop : MonoBehaviour
{
    [Range(-500, 500)]
    public float rotationSpeed;

    [Space]
    public bool X;
    public bool Y;
    public bool Z;
    [Space]
    public bool localRotation;

    private Vector3 rotationVector;
    private Transform trans;
    private void Awake()
    {
        trans = this.transform;
    }

   private void Update()
    {

        float x = X ? 1 : 0;
        float y = Y ? 1 : 0;
        float z = Z ? 1 : 0;

        rotationVector = new Vector3(x, y, z);

        trans.Rotate(rotationVector, rotationSpeed * Time.deltaTime, localRotation ? Space.Self: Space.World);
    }
}
}
