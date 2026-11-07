using UnityEngine;

namespace Aevareth.Platformer
{
    /// <summary>
    /// Reusable 2D side-scrolling exploration movement. Configure in the Unity Editor.
    /// Attach to the existing chibi player with Rigidbody2D and CapsuleCollider2D.
    /// Does not create visuals or change battle/collection systems.
    /// </summary>
    [RequireComponent(typeof(Rigidbody2D), typeof(Collider2D))]
    [DisallowMultipleComponent]
    public sealed class ExplorationPlatformerMotor2D : MonoBehaviour
    {
        [Header("Ground")]
        [SerializeField, Min(0.1f)] private float moveSpeed = 3.3f;
        [SerializeField, Min(0.1f)] private float jumpSpeed = 8.8f;
        [SerializeField, Min(0.1f)] private float maxFallSpeed = 12f;
        [SerializeField, Range(0f, 0.4f)] private float coyoteTime = 0.12f;
        [SerializeField, Range(0f, 0.4f)] private float jumpBufferTime = 0.12f;
        [SerializeField] private Transform groundProbe;
        [SerializeField, Min(0.01f)] private float groundProbeRadius = 0.16f;
        [SerializeField] private LayerMask groundMask;

        [Header("Ladders")]
        [SerializeField, Min(0.1f)] private float climbSpeed = 2.6f;
        [SerializeField] private string ladderTag = "Ladder";

        [Header("Optional Animation")]
        [SerializeField] private Animator animator;
        [SerializeField] private SpriteRenderer spriteRenderer;

        private Rigidbody2D body;
        private float initialGravityScale;
        private float horizontal;
        private float vertical;
        private float lastGroundedAt = float.NegativeInfinity;
        private float lastJumpAt = float.NegativeInfinity;
        private bool isGrounded;
        private bool isClimbing;
        private bool inputEnabled = true;
        private readonly System.Collections.Generic.HashSet<Collider2D> ladders =
            new System.Collections.Generic.HashSet<Collider2D>();

        public bool IsGrounded => isGrounded;
        public bool IsClimbing => isClimbing;
        public Vector2 Velocity => body != null ? body.linearVelocity : Vector2.zero;

        private void Awake()
        {
            body = GetComponent<Rigidbody2D>();
            initialGravityScale = body.gravityScale;
            body.freezeRotation = true;
            if (body.bodyType != RigidbodyType2D.Dynamic)
                Debug.LogWarning("Platformer motor requires a Dynamic Rigidbody2D.", this);
        }

        private void OnDisable()
        {
            if (body != null) body.gravityScale = initialGravityScale;
            ladders.Clear();
            isClimbing = false;
            horizontal = vertical = 0f;
        }

        /// <summary>Connect existing portrait UI left/right buttons or joystick to this.</summary>
        public void SetMoveInput(float value) { horizontal = inputEnabled ? Mathf.Clamp(value, -1f, 1f) : 0f; }

        /// <summary>Connect existing up/down buttons or virtual joystick to this.</summary>
        public void SetVerticalInput(float value) { vertical = inputEnabled ? Mathf.Clamp(value, -1f, 1f) : 0f; }

        /// <summary>Call on jump button press, not every frame while held.</summary>
        public void PressJump()
        {
            if (inputEnabled) lastJumpAt = Time.time;
        }

        /// <summary>Pause controls during dialogue/battle interactions.</summary>
        public void SetInputEnabled(bool enabled)
        {
            inputEnabled = enabled;
            if (!enabled)
            {
                horizontal = vertical = 0f;
                lastJumpAt = float.NegativeInfinity;
            }
        }

        private void FixedUpdate()
        {
            Vector2 probe = groundProbe != null
                ? (Vector2)groundProbe.position
                : (Vector2)transform.position + Vector2.down * 0.5f;

            isGrounded = Physics2D.OverlapCircle(probe, groundProbeRadius, groundMask) != null;
            if (isGrounded) lastGroundedAt = Time.time;

            ladders.RemoveWhere(c => c == null || !c.enabled || !c.gameObject.activeInHierarchy);
            bool nearLadder = ladders.Count > 0;
            if (!nearLadder) isClimbing = false;
            else if (Mathf.Abs(vertical) > 0.1f) isClimbing = true;

            if (isClimbing && nearLadder)
            {
                body.gravityScale = 0f;
                body.linearVelocity = new Vector2(horizontal * moveSpeed, vertical * climbSpeed);
                if (lastJumpAt + jumpBufferTime >= Time.time)
                {
                    isClimbing = false;
                    lastJumpAt = float.NegativeInfinity;
                    body.gravityScale = initialGravityScale;
                    body.linearVelocity = new Vector2(horizontal * moveSpeed, jumpSpeed);
                }
            }
            else
            {
                body.gravityScale = initialGravityScale;
                float fallVelocity = Mathf.Max(body.linearVelocity.y, -maxFallSpeed);
                if (Time.time - lastJumpAt <= jumpBufferTime &&
                    Time.time - lastGroundedAt <= coyoteTime)
                {
                    fallVelocity = jumpSpeed;
                    lastJumpAt = lastGroundedAt = float.NegativeInfinity;
                }
                body.linearVelocity = new Vector2(horizontal * moveSpeed, fallVelocity);
            }

            if (spriteRenderer != null && Mathf.Abs(horizontal) > 0.01f)
                spriteRenderer.flipX = horizontal < 0f;

            if (animator != null)
            {
                SetAnimatorFloatIfPresent("Speed", Mathf.Abs(horizontal));
                SetAnimatorFloatIfPresent("VerticalSpeed", body.linearVelocity.y);
                SetAnimatorBoolIfPresent("Grounded", isGrounded);
                SetAnimatorBoolIfPresent("Climbing", isClimbing);
            }
        }

        private void OnTriggerEnter2D(Collider2D other)
        {
            if (other.CompareTag(ladderTag)) ladders.Add(other);
        }

        private void OnTriggerExit2D(Collider2D other)
        {
            ladders.Remove(other);
            if (ladders.Count == 0) isClimbing = false;
        }

        private void SetAnimatorFloatIfPresent(string name, float value)
        {
            foreach (var parameter in animator.parameters)
                if (parameter.name == name && parameter.type == AnimatorControllerParameterType.Float)
                { animator.SetFloat(name, value); return; }
        }

        private void SetAnimatorBoolIfPresent(string name, bool value)
        {
            foreach (var parameter in animator.parameters)
                if (parameter.name == name && parameter.type == AnimatorControllerParameterType.Bool)
                { animator.SetBool(name, value); return; }
        }

        private void OnDrawGizmosSelected()
        {
            Gizmos.color = Color.green;
            Vector3 position = groundProbe != null ? groundProbe.position : transform.position + Vector3.down * 0.5f;
            Gizmos.DrawWireSphere(position, groundProbeRadius);
        }
    }
}
