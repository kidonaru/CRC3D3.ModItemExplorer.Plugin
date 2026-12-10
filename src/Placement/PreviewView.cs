using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace CRC3D3.ModItemExplorer.Plugin
{
    /// <summary>
    /// 仮配置を Layer に置いて、ゲームのカメラに重ねた Overlay カメラだけで描く。
    /// ゲームのカメラの深度に仮配置が入らないので、画面中心の深度から仮配置の奥にある見えている面の点 (hit) が取れる。
    /// Begin から End までの間だけゲームのカメラを書き換え、End で元に戻す
    /// </summary>
    internal sealed class PreviewView
    {
        /// <summary>名前が無く、ゲームのカメラと主なライトが描く層</summary>
        public const int Layer = 29;

        private static readonly int DepthTextureId = Shader.PropertyToID("_CameraDepthTexture");
        private static readonly Vector3 ScreenCenter = new Vector3(0.5f, 0.5f, 0f);

        private Camera _baseCamera;
        private UniversalAdditionalCameraData _baseData;
        private bool _baseRequiredDepth;
        private bool _baseDrewLayer;
        private Camera _overlay;
        private RenderTexture _sample;
        private bool _pending;

        /// <summary>読み出しの結果が End より後に届いたときに捨てるための番号</summary>
        private int _generation;

        private bool _active;

        /// <summary>画面中心の見えている面の点。まだ読めていないか、何も描かれていなければ null</summary>
        public Vector3? hit { get; private set; }

        public void Begin()
        {
            _active = true;
        }

        public void End()
        {
            _active = false;
            Restore();
            hit = null;
            _pending = false;
            _generation++;
            if (_sample != null)
            {
                _sample.Release();
                Object.Destroy(_sample);
                _sample = null;
            }
        }

        /// <summary>毎フレーム呼ぶ</summary>
        public void Update()
        {
            if (!_active)
            {
                return;
            }

            var camera = GameMain.MainCamera != null ? GameMain.MainCamera.camera : null;
            if (camera != _baseCamera || _overlay == null)
            {
                Restore();
                if (camera == null || !Setup(camera))
                {
                    return;
                }
            }

            _overlay.fieldOfView = camera.fieldOfView;
            _overlay.nearClipPlane = camera.nearClipPlane;
            _overlay.farClipPlane = camera.farClipPlane;
        }

        private bool Setup(Camera camera)
        {
            var data = camera.GetUniversalAdditionalCameraData();
            if (data == null || data.renderType != CameraRenderType.Base)
            {
                return false;
            }

            _baseCamera = camera;
            _baseData = data;
            _baseRequiredDepth = data.requiresDepthTexture;
            _baseDrewLayer = (camera.cullingMask & (1 << Layer)) != 0;

            data.requiresDepthTexture = true;
            camera.cullingMask &= ~(1 << Layer);

            var go = new GameObject("ModItemExplorer Preview Camera");
            go.transform.SetParent(camera.transform, false);
            _overlay = go.AddComponent<Camera>();
            _overlay.CopyFrom(camera);
            _overlay.cullingMask = 1 << Layer;
            _overlay.targetTexture = null;
            var overlayData = _overlay.GetUniversalAdditionalCameraData();
            overlayData.renderType = CameraRenderType.Overlay;
            // ゲームのカメラの深度で前後を判定し、手前の物に隠れるようにする
            overlayData.m_ClearDepth = false;
            data.cameraStack.Add(_overlay);

            RenderPipelineManager.endCameraRendering += OnEndCameraRendering;
            return true;
        }

        private void Restore()
        {
            RenderPipelineManager.endCameraRendering -= OnEndCameraRendering;

            if (_baseData != null)
            {
                _baseData.cameraStack.Remove(_overlay);
                _baseData.requiresDepthTexture = _baseRequiredDepth;
            }
            if (_baseCamera != null && _baseDrewLayer)
            {
                _baseCamera.cullingMask |= 1 << Layer;
            }
            if (_overlay != null)
            {
                Object.Destroy(_overlay.gameObject);
            }

            _baseCamera = null;
            _baseData = null;
            _overlay = null;
        }

        /// <summary>ゲームのカメラを描き終えた直後に、深度の画面中心を 1 画素に写して GPU から非同期に読む</summary>
        private void OnEndCameraRendering(ScriptableRenderContext context, Camera camera)
        {
            if (camera != _baseCamera || _pending)
            {
                return;
            }

            var depth = Shader.GetGlobalTexture(DepthTextureId);
            if (depth == null)
            {
                return;
            }

            if (_sample == null)
            {
                _sample = new RenderTexture(1, 1, 0, RenderTextureFormat.RFloat);
                _sample.Create();
            }

            var ray = camera.ViewportPointToRay(ScreenCenter);
            var forward = camera.transform.forward;
            var near = camera.nearClipPlane;
            var far = camera.farClipPlane;
            var generation = _generation;
            _pending = true;

            var cmd = new CommandBuffer { name = "ModItemExplorer Preview Depth" };
            cmd.Blit(depth, _sample, Vector2.zero, new Vector2(ScreenCenter.x, ScreenCenter.y));
            cmd.RequestAsyncReadback(_sample, request =>
            {
                if (generation != _generation)
                {
                    return;
                }
                _pending = false;
                if (request.hasError)
                {
                    return;
                }

                var eyeDepth = EyeDepth(request.GetData<float>()[0], near, far);
                hit = eyeDepth.HasValue
                    ? ray.GetPoint(eyeDepth.Value / Vector3.Dot(ray.direction, forward))
                    : (Vector3?)null;
            });
            context.ExecuteCommandBuffer(cmd);
            cmd.Release();
        }

        /// <summary>深度バッファーの値をカメラからの奥行きに直す。遠くの面 (何も描かれていない) なら null</summary>
        private static float? EyeDepth(float raw, float near, float far)
        {
            if (SystemInfo.usesReversedZBuffer)
            {
                if (raw <= 0f)
                {
                    return null;
                }
                return 1f / ((far / near - 1f) / far * raw + 1f / far);
            }

            if (raw >= 1f)
            {
                return null;
            }
            return 1f / ((1f - far / near) / far * raw + far / near / far);
        }
    }
}
