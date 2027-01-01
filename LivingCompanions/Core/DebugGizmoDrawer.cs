using UnityEngine;

namespace LivingCompanions.Core
{
    public static class DebugGizmoDrawer
    {
        private static Material _glLineMaterial;
        private static bool _glShaderChecked;

        private static bool EnsureMaterial()
        {
            if (_glLineMaterial != null) return true;
            if (_glShaderChecked) return false;
            _glShaderChecked = true;

            Shader shader = Shader.Find("Hidden/Internal-Colored");
            if (shader == null) return false;

            _glLineMaterial = new Material(shader)
            {
                hideFlags = HideFlags.HideAndDontSave
            };
            _glLineMaterial.SetInt("_SrcBlend", 5);
            _glLineMaterial.SetInt("_DstBlend", 10);
            _glLineMaterial.SetInt("_Cull", 0);
            _glLineMaterial.SetInt("_ZWrite", 0);
            _glLineMaterial.SetInt("_ZTest", 8);
            return true;
        }

        public static bool BeginQuads()
        {
            if (Event.current == null || Event.current.type != EventType.Repaint) return false;
            if (!EnsureMaterial()) return false;

            GL.PushMatrix();
            GL.LoadPixelMatrix(0f, Screen.width, Screen.height, 0f);
            _glLineMaterial.SetPass(0);
            GL.Begin(GL.QUADS);
            return true;
        }

        public static void EndQuads()
        {
            GL.End();
            GL.PopMatrix();
        }

        public static void DrawScreenCircle(Camera cam, Vector3 center, float worldRadius, int segments, Color color)
        {
            if (cam == null) return;

            Vector3 toCenter = center - cam.transform.position;
            float dist = toCenter.magnitude;
            if (dist <= worldRadius + 0.01f) return;

            Vector3 normal = toCenter / dist;
            Vector3 refUp = Mathf.Abs(Vector3.Dot(normal, Vector3.up)) > 0.9f ? Vector3.right : Vector3.up;
            Vector3 ortho1 = Vector3.Cross(normal, refUp).normalized;
            Vector3 ortho2 = Vector3.Cross(normal, ortho1).normalized;

            float step = Mathf.PI * 2f / segments;
            Vector3 prev = center + ortho1 * worldRadius;
            for (int i = 1; i <= segments; i++)
            {
                float angle = step * i;
                Vector3 next = center + (ortho1 * Mathf.Cos(angle) + ortho2 * Mathf.Sin(angle)) * worldRadius;
                DrawLine3D(cam, prev, next, color);
                prev = next;
            }
        }

        public static void DrawAxes(Camera cam, Vector3 origin, Quaternion rotation, float length = 0.14f)
        {
            if (cam == null) return;

            DrawLine3D(cam, origin, origin + (rotation * Vector3.right) * length, new Color(1f, 0.25f, 0.25f, 0.95f));
            DrawLine3D(cam, origin, origin + (rotation * Vector3.up) * length, new Color(0.25f, 1f, 0.35f, 0.95f));
            DrawLine3D(cam, origin, origin + (rotation * Vector3.forward) * length, new Color(0.3f, 0.65f, 1f, 0.95f));
        }

        public static void DrawLine3D(Camera cam, Vector3 a, Vector3 b, Color color)
        {
            if (cam == null) return;

            Vector3 sa = cam.WorldToScreenPoint(a);
            Vector3 sb = cam.WorldToScreenPoint(b);
            if (sa.z <= 0.05f || sb.z <= 0.05f) return;

            Vector2 p1 = new Vector2(sa.x, Screen.height - sa.y);
            Vector2 p2 = new Vector2(sb.x, Screen.height - sb.y);
            Vector2 dir = p2 - p1;
            float len = dir.magnitude;
            if (len < 0.5f) return;

            Vector2 normal = new Vector2(-dir.y / len, dir.x / len);
            GL.Color(color);
            GL.Vertex(p1 - normal);
            GL.Vertex(p1 + normal);
            GL.Vertex(p2 + normal);
            GL.Vertex(p2 - normal);
        }
    }
}
