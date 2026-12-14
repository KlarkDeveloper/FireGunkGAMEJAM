using System;
using UnityEngine;

public sealed class BulletCasing : MonoBehaviour
{
    private Action<BulletCasing> onFinished;
    private SpriteRenderer spriteRenderer;
    private Color originalColor;

    private Vector3 velocity;
    private Vector3 gravityDirection;
    private Vector3 rotationAxis;

    private float gravity;
    private float rotationSpeed;
    private float lifetime;
    private float fadeDuration;
    private float elapsedTime;

    public void Initialize(Action<BulletCasing> finishedCallback)
    {
        onFinished = finishedCallback;

        spriteRenderer = GetComponentInChildren<SpriteRenderer>();

        if (spriteRenderer != null)
            originalColor = spriteRenderer.color;
    }

    public void Launch(
        Vector3 position,
        Quaternion rotation,
        Vector3 right,
        Vector3 up,
        Vector3 forward,
        float horizontalSpeed,
        float verticalSpeed,
        float gravityStrength,
        float rotationSpeed,
        float lifetime,
        float fadeDuration)
    {
        transform.SetPositionAndRotation(position, rotation);

        Vector3 screenRight = right.normalized;
        Vector3 screenUp = up.normalized;

        velocity =
            screenRight * horizontalSpeed +
            screenUp * verticalSpeed;

        gravityDirection = -screenUp;
        rotationAxis = forward.normalized;

        gravity = gravityStrength;
        this.rotationSpeed = rotationSpeed;
        this.lifetime = Mathf.Max(0.1f, lifetime);
        this.fadeDuration = Mathf.Clamp(fadeDuration, 0f, this.lifetime);

        elapsedTime = 0f;

        // Cada casquillo reutilizado comienza completamente opaco.
        if (spriteRenderer != null)
            spriteRenderer.color = originalColor;
    }

    private void Update()
    {
        float deltaTime = Time.deltaTime;
        elapsedTime += deltaTime;

        // Gravedad falsa: sin Rigidbody ni colisiones.
        velocity += gravityDirection * gravity * deltaTime;
        transform.position += velocity * deltaTime;

        // Rotación alrededor del eje de profundidad del sprite.
        transform.Rotate(
            rotationAxis,
            rotationSpeed * deltaTime,
            Space.World);

        // Desvanece al final de su vida.
        float fadeStartTime = lifetime - fadeDuration;

        if (spriteRenderer != null && elapsedTime >= fadeStartTime)
        {
            float fadeProgress = fadeDuration > 0f
                ? Mathf.Clamp01((elapsedTime - fadeStartTime) / fadeDuration)
                : 1f;

            Color color = originalColor;
            color.a = originalColor.a * (1f - fadeProgress);
            spriteRenderer.color = color;
        }

        // Solo regresa al pool después de terminar el fade.
        if (elapsedTime >= lifetime)
            onFinished?.Invoke(this);
    }
}