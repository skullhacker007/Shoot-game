using UnityEngine;
using UnityEngine.InputSystem;

/// <summary>
/// Moves Banana Man with WASD or the arrow keys and turns him to face the direction of travel.
/// Added automatically by CharacterSpawner.
/// </summary>
public class BananaManController : MonoBehaviour
{
    [SerializeField] private float moveSpeed = 4f;
    [SerializeField] private float turnSpeed = 720f;

    private void Update()
    {
        Keyboard keyboard = Keyboard.current;
        if (keyboard == null)
        {
            return;
        }

        float x = 0f;
        float z = 0f;

        if (keyboard.aKey.isPressed || keyboard.leftArrowKey.isPressed) x -= 1f;
        if (keyboard.dKey.isPressed || keyboard.rightArrowKey.isPressed) x += 1f;
        if (keyboard.sKey.isPressed || keyboard.downArrowKey.isPressed) z -= 1f;
        if (keyboard.wKey.isPressed || keyboard.upArrowKey.isPressed) z += 1f;

        Vector3 input = new Vector3(x, 0f, z);
        if (input.sqrMagnitude < 0.01f)
        {
            return;
        }

        input.Normalize();

        transform.position += input * moveSpeed * Time.deltaTime;

        Quaternion targetRotation = Quaternion.LookRotation(input);
        transform.rotation = Quaternion.RotateTowards(transform.rotation, targetRotation, turnSpeed * Time.deltaTime);
    }
}
