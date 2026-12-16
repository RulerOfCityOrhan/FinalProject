namespace FinalProject.Player
{
    using UnityEngine;

    /// <summary>
    /// Haritadaki otomatik dönüşler için. Yolun dönemeç noktasına bir Box Collider (Is Trigger) koy,
    /// bu scripti ekle ve objenin mavi okunu (forward, Z ekseni) yeni koşu yönüne çevir.
    /// Oyuncu içinden geçince koşu yönü yumuşakça o yöne döner (hız: FirstPersonController.turnSpeed).
    /// </summary>
    [RequireComponent(typeof(Collider))]
    public class TurnTrigger : MonoBehaviour
    {
        [Tooltip("Boşsa bu objenin forward yönü kullanılır.")]
        public Transform directionOverride;
        [Tooltip("Sadece ilk geçişte çalışsın.")]
        public bool triggerOnce = true;

        private bool used;

        private Vector3 RunDirection => (directionOverride != null ? directionOverride : transform).forward;

        private void Reset()
        {
            GetComponent<Collider>().isTrigger = true;
        }

        private void OnTriggerEnter(Collider other)
        {
            if (used && triggerOnce) return;

            var player = other.GetComponentInParent<FirstPersonController>();
            if (player == null) return;

            player.SetRunDirection(RunDirection);
            used = true;
        }

        private void OnDrawGizmos()
        {
            Gizmos.color = Color.cyan;
            Vector3 start = transform.position + Vector3.up * 0.5f;
            Vector3 end = start + RunDirection * 3f;
            Gizmos.DrawLine(start, end);
            Gizmos.DrawSphere(end, 0.15f);
        }
    }
}
