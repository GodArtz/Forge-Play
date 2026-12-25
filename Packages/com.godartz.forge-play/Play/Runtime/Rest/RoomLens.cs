using System;
using UnityEngine;
using UnityEngine.Rendering;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// O que a lente faz a mais dentro de um quarto: sombra nos cantos, névoa, desfoque de longe e a vista borrada atrás dos vidros.
    /// Cada parte desligada não custa nada. Só a câmera de quem anda passa por aqui.
    /// </summary>
    internal sealed class RoomLens : IDisposable {
        private static readonly int Tan = Shader.PropertyToID("_Tan"), Mist = Shader.PropertyToID("_Mist"), MoodAt = Shader.PropertyToID("_Mood"),
            Corners = Shader.PropertyToID("_Corners"), Far = Shader.PropertyToID("_Far"), Low = Shader.PropertyToID("_Low"), Back = Shader.PropertyToID("_FrBack"), Glass = Shader.PropertyToID("_FrGlass");

        private readonly Camera _camera;
        private readonly Material _material = new Material(Shader.Find("Hidden/GodArtz/Forge/Mood"));
        private CommandBuffer _copy, _done;
        private float _corner, _far, _mist, _glass;

        /// <summary>A distância de cada ponto é precisa.</summary>
        public bool Deep => _corner > 0f || _far > 0f || _mist > 0f || _glass > 0f;

        public RoomLens(Camera camera) { _camera = camera; }

        /// <param name="glass">O tamanho da mancha atrás dos vidros. Zero: nada é copiado.</param>
        public void Use(RestTone tone, float glass, Color mist) {
            // Na qualidade leve ficam só os filtros que não custam nada.
            var light = Lab.Quality == LabQuality.Light;
            (_corner, _far, _mist) = light ? (0f, 0f, 0f) : (tone.corner, tone.far, tone.mist);
            if (light) glass = 0f;
            _material.SetVector(Mist, new Vector4(mist.r, mist.g, mist.b, _mist * 0.09f));
            _material.SetVector(MoodAt, new Vector4(_corner, _far * 0.022f, Mathf.Lerp(9f, 3f, _far), Mathf.Lerp(20f, 9f, _far)));
            if (Mathf.Approximately(_glass, glass)) return;
            _glass = glass;
            Loose();
            if (glass <= 0f) return;
            _copy = new CommandBuffer { name = "Forge vista do vidro" };
            _copy.GetTemporaryRT(Back, -2, -2, 0, FilterMode.Bilinear, RenderTextureFormat.DefaultHDR);
            _copy.Blit(BuiltinRenderTextureType.CurrentActive, Back, _material, 6);
            _copy.SetGlobalTexture(Back, Back);
            _copy.SetGlobalFloat(Glass, glass);
            _done = new CommandBuffer { name = "Forge vista do vidro, fim" };
            _done.SetGlobalFloat(Glass, 0f);
            _done.ReleaseTemporaryRT(Back);
            _camera.AddCommandBuffer(CameraEvent.BeforeForwardAlpha, _copy);
            _camera.AddCommandBuffer(CameraEvent.AfterForwardAlpha, _done);
        }

        /// <summary>A imagem com cantos, névoa e desfoque, para a lente seguir dela. Null: não há o que fazer. Quem recebe a devolve.</summary>
        public RenderTexture Paint(RenderTexture from) {
            if (_corner <= 0f && _far <= 0f && _mist <= 0f) return null;
            var tall = Mathf.Tan(_camera.fieldOfView * 0.5f * Mathf.Deg2Rad);
            _material.SetVector(Tan, new Vector4(tall * from.width / from.height, tall, 0f, 0f));
            RenderTexture corners = null, far = null;
            if (_corner > 0f) {
                RenderTexture New() => RenderTexture.GetTemporary(from.width / 2, from.height / 2, 0, RenderTextureFormat.R8, RenderTextureReadWrite.Linear);
                var low = RenderTexture.GetTemporary(from.width / 2, from.height / 2, 0, RenderTextureFormat.RFloat);
                low.filterMode = FilterMode.Point;
                Graphics.Blit(from, low, _material, 5);
                _material.SetTexture(Low, low);
                var rough = New();
                corners = New();
                Graphics.Blit(from, rough, _material, 0);
                Graphics.Blit(rough, corners, _material, 1);
                RenderTexture.ReleaseTemporary(rough);
                RenderTexture.ReleaseTemporary(low);
            }
            if (_far > 0f) {
                RenderTexture New() => RenderTexture.GetTemporary(from.width / 2, from.height / 2, 0, RenderTextureFormat.ARGBHalf);
                var only = New();
                far = New();
                Graphics.Blit(from, only, _material, 2);
                Graphics.Blit(only, far, _material, 3);
                RenderTexture.ReleaseTemporary(only);
            }
            _material.SetTexture(Corners, corners != null ? corners : (Texture)Texture2D.whiteTexture);
            _material.SetTexture(Far, far != null ? far : (Texture)Texture2D.blackTexture);
            var to = RenderTexture.GetTemporary(from.width, from.height, 0, from.format);
            Graphics.Blit(from, to, _material, 4);
            if (corners != null) RenderTexture.ReleaseTemporary(corners);
            if (far != null) RenderTexture.ReleaseTemporary(far);
            return to;
        }

        private void Loose() {
            if (_copy == null) return;
            if (_camera != null) {
                _camera.RemoveCommandBuffer(CameraEvent.BeforeForwardAlpha, _copy);
                _camera.RemoveCommandBuffer(CameraEvent.AfterForwardAlpha, _done);
            }
            _copy.Release();
            _done.Release();
            _copy = _done = null;
            Shader.SetGlobalFloat(Glass, 0f);
        }

        public void Dispose() {
            Loose();
            Object.Destroy(_material);
        }
    }
}
