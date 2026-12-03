using UnityEngine;

namespace MarsOutpost.World3D
{
    /// <summary>
    /// Applies real-time Contrast Adaptive Sharpening (CAS) and subtle filmic contrast
    /// directly on the 3D Main Camera before ScreenSpaceOverlay UI is drawn.
    /// </summary>
    [RequireComponent(typeof(Camera))]
    [ExecuteAlways]
    public class CrispCameraPostFX : MonoBehaviour
    {
        [Range(0f, 1.5f)] public float sharpen = 1.05f;
        [Range(0.85f, 1.3f)] public float contrast = 1.07f;
        [Range(0.85f, 1.35f)] public float saturation = 1.11f;
        [Range(0.75f, 1.35f)] public float exposure = 1.06f;

        private Shader _shader;
        private Material _mat;

        private void OnEnable()
        {
#if (UNITY_WEBGL || UNITY_ANDROID || UNITY_IOS) && !UNITY_EDITOR
            // Skip fullscreen offscreen blit pass on WebGL & mobile GPUs for smooth 60fps performance
            enabled = false;
            return;
#else
            EnsureMaterial();
#endif
        }

        private void OnDisable()
        {
            if (_mat != null)
            {
                if (Application.isPlaying) Destroy(_mat);
                else DestroyImmediate(_mat);
                _mat = null;
            }
        }

        private void EnsureMaterial()
        {
            if (_shader == null)
            {
                _shader = Resources.Load<Shader>("Shaders/MarsCrispPostFX");
                if (_shader == null)
                    _shader = Shader.Find("Hidden/MarsCrispPostFX");
            }
            if (_shader != null && _shader.isSupported && _mat == null)
            {
                _mat = new Material(_shader);
                _mat.hideFlags = HideFlags.HideAndDontSave;
            }
        }

        private void OnRenderImage(RenderTexture src, RenderTexture dest)
        {
            EnsureMaterial();
            if (_mat == null)
            {
                Graphics.Blit(src, dest);
                return;
            }

            _mat.SetFloat("_Sharpen", sharpen);
            _mat.SetFloat("_Contrast", contrast);
            _mat.SetFloat("_Saturation", saturation);
            _mat.SetFloat("_Exposure", exposure);
            Graphics.Blit(src, dest, _mat, 0);
        }
    }
}
