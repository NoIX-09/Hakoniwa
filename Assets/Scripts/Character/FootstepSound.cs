using UnityEngine;

/// <summary>按移动距离触发的轻量脚步声。</summary>
public class FootstepSound : MonoBehaviour
{
    [SerializeField] private CharacterController controller;
    [SerializeField] private float strideDistance = 0.56f;
    private float accumulated;
    private float blockedTime;

    public void Setup(CharacterController characterController)
    {
        controller = characterController;
    }

    private void Update()
    {
        if (controller == null) controller = GetComponent<CharacterController>();
        if (controller == null || GameInput.ModalUiOpen) return;

        Vector3 velocity = controller.velocity;
        velocity.y = 0f;
        float speed = velocity.magnitude;
        if (!controller.isGrounded || speed < 0.25f)
        {
            accumulated = Mathf.Min(accumulated, strideDistance * 0.4f);
            return;
        }

        accumulated += speed * Time.deltaTime;
        if (accumulated >= strideDistance)
        {
            accumulated = 0f;
            if (CozyAudio.Instance != null)
            {
                float intensity = Mathf.Clamp(speed / 2.3f, 0.65f, 1.15f);
                CozyAudio.Instance.PlayFootstep(intensity);
            }
        }
    }
}
