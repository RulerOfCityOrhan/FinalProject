namespace FinalProject.Level
{
    using UnityEngine;

    /// <summary>
    /// Bir yol parçasının (Plane veya herhangi bir mesh) sol ve sağ kenarına görünmez duvar koyar.
    /// Duvarlar oyun başlarken yolun çocuğu olarak oluşturulur, böylece yol döndürülse/ölçeklense de kenarı takip eder.
    /// Dönemeçli yollarda her düz parçaya ayrı ayrı ekle.
    /// Editörde duvarlar kırmızı tel kafes olarak görünür.
    /// </summary>
    [RequireComponent(typeof(MeshFilter))]
    public class RoadEdgeWalls : MonoBehaviour
    {
        [Tooltip("Duvar yüksekliği (metre).")]
        public float wallHeight = 5f;
        [Tooltip("Duvar kalınlığı (metre).")]
        public float wallThickness = 1f;
        [Tooltip("Duvarları yolun kenarından içeri çeker (metre). 0 = tam kenarda.")]
        public float inset = 0f;
        [Tooltip("Duvarların katmanı. 'Ignore Raycast' önerilir: zemin kontrolü ve ileride telekinezi raycast'leri duvara takılmaz.")]
        public string wallLayer = "Ignore Raycast";

        private void Awake()
        {
            for (int side = -1; side <= 1; side += 2)
            {
                GetWallLocal(side, out Vector3 center, out Vector3 size);

                var wall = new GameObject(side < 0 ? "InvisibleWall_Left" : "InvisibleWall_Right");
                int layer = LayerMask.NameToLayer(wallLayer);
                if (layer >= 0) wall.layer = layer;

                wall.transform.SetParent(transform, false);
                wall.transform.localPosition = center;
                wall.transform.localRotation = Quaternion.identity;
                wall.transform.localScale = Vector3.one;

                var box = wall.AddComponent<BoxCollider>();
                box.size = size;
            }
        }

        /// <summary>Duvarın bu objenin yerel uzayındaki merkezi ve boyutu (ölçek hesaba katılarak metre cinsinden doğru çıkar).</summary>
        private void GetWallLocal(int side, out Vector3 center, out Vector3 size)
        {
            Bounds b = GetComponent<MeshFilter>().sharedMesh.bounds;
            Vector3 s = transform.lossyScale;
            float sx = Mathf.Max(Mathf.Abs(s.x), 0.0001f);
            float sy = Mathf.Max(Mathf.Abs(s.y), 0.0001f);

            float edgeX = side < 0 ? b.min.x : b.max.x;
            float x = edgeX + side * (wallThickness * 0.5f - inset) / sx;
            float y = b.max.y + (wallHeight * 0.5f) / sy;

            center = new Vector3(x, y, b.center.z);
            size = new Vector3(wallThickness / sx, wallHeight / sy, b.size.z);
        }

        private void OnDrawGizmos()
        {
            var mf = GetComponent<MeshFilter>();
            if (mf == null || mf.sharedMesh == null) return;

            Gizmos.color = new Color(1f, 0.2f, 0.2f, 0.8f);
            Gizmos.matrix = transform.localToWorldMatrix;
            for (int side = -1; side <= 1; side += 2)
            {
                GetWallLocal(side, out Vector3 center, out Vector3 size);
                Gizmos.DrawWireCube(center, size);
            }
        }
    }
}
