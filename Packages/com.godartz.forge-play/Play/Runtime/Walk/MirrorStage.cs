using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>Os botões ao lado de cada espelho do mapa: modo e resolução. Cada espelho guarda os seus.</summary>
    internal sealed class MirrorStage : IDisposable {
        private const float PageWidth = 520f, PageHeight = 1016f, Inner = PageWidth - 60f;

        private readonly WallPage _page;
        private readonly Material _dark;
        private readonly Label[] _status = new Label[Mirrors.Spots];

        /// <summary>O painel do espelho do estúdio, que some com os outros de lá.</summary>
        public GameObject InStudio { get; }
        internal List<GameObject> Panels => _page.Parts;

        public MirrorStage(Transform avatar, Transform parent, TestRoom room) {
            _page = new WallPage(parent, "Botões dos espelhos", PageWidth * Mirrors.Spots, PageHeight) { Viewer = avatar };
            _dark = new Material(Shader.Find("Standard")) { color = new Color(0.05f, 0.05f, 0.06f) };
            _dark.SetFloat("_Glossiness", 0.1f);
            for (var i = 0; i < Mirrors.Spots; i++) Fill(i);
            Vector3 At(int spot) => room.Root.InverseTransformPoint(room.MirrorSpots[spot]);
            Stand(room.Root, 0, At(0) + new Vector3(-1.82f, 1.35f, -0.08f), -14f, 0.72f);
            // No estúdio o vão entre o espelho e o painel das predefinições é estreito.
            InStudio = Stand(room.Root, 1, At(1) + new Vector3(-1.64f, 1.45f, -0.12f), -8f, 0.52f);
            InStudio.AddComponent<StudioKeep>();
        }

        private void Fill(int spot) {
            var box = WallPage.Area(_page.Root, spot * PageWidth, 0f, PageWidth, PageHeight, WallPage.Back);
            WallPage.Line(box, Mirrors.SpotNames[spot], 40f, 30f, 18f, Inner, 60f, FontStyle.Bold);
            _status[spot] = WallPage.Line(box, "", 28f, 30f, 78f, Inner, 44f);
            _status[spot].style.color = WallPage.Dim;
            WallPage.Line(box, "Modo", 30f, 30f, 142f, Inner, 40f);
            for (var i = 0; i < Mirrors.RoomNames.Length; i++) {
                var k = (RoomMirrorKind)i;
                var x = 30f;
                _page.Button(box, ref x, Mirrors.RoomNames[i], Mirrors.RoomNotes[i], () => Mirrors.SetRoom(spot, k), 190f + i * 116f, Inner, 100f, 40f, () => Mirrors.RoomOf(spot) == k);
            }
            WallPage.Line(box, "Resolução", 30f, 30f, 566f, Inner, 40f);
            for (var i = 0; i < Mirrors.SizeNames.Length; i++) {
                var size = (MirrorSize)i;
                var x = 30f;
                _page.Button(box, ref x, Mirrors.SizeNames[i], Mirrors.SizeNotes[i], () => Mirrors.SetSize(spot, size), 614f + i * 116f, Inner, 100f, 40f, () => Mirrors.SizeOf(spot) == size);
            }
        }

        private GameObject Stand(Transform parent, int spot, Vector3 at, float turn, float width) {
            var t = new GameObject("Botões do espelho").transform;
            t.SetParent(parent, false);
            t.localPosition = at;
            t.localRotation = Quaternion.Euler(0f, turn, 0f);
            var height = width * PageHeight / PageWidth;
            _page.Show(t, "Página", new Rect(spot * PageWidth, 0f, PageWidth, PageHeight), Vector3.zero, new Vector2(width, height), true);
            var back = GameObject.CreatePrimitive(PrimitiveType.Cube);
            back.name = "Fundo";
            back.transform.SetParent(t, false);
            back.transform.localPosition = new Vector3(0f, 0f, 0.05f);
            back.transform.localScale = new Vector3(width + 0.05f, height + 0.05f, 0.08f);
            back.GetComponent<Renderer>().sharedMaterial = _dark;
            return t.gameObject;
        }

        public string Aim(Ray ray, bool use, bool hold, ref float wheel) {
            var hint = _page.Aim(ray, use, hold, ref wheel);
            return hint == "" ? "Botões do espelho" : hint;
        }

        /// <param name="on">O espelho mais perto está ligado.</param>
        /// <param name="pixels">Tamanho da imagem dele agora.</param>
        /// <param name="little">Faltou memória de vídeo e a imagem saiu menor.</param>
        /// <param name="eye">Quem olha: longe da vista dele a página dorme.</param>
        public void Tick(Transform eye, bool on, Vector2Int pixels, bool little) {
            var away = !_page.InView(eye);
            _page.Rest(away);
            if (away || !_page.Tick()) return;
            for (var i = 0; i < _status.Length; i++)
                WallPage.Set(_status[i], i != Mirrors.Spot ? "Parado: você está longe" : !on ? "Desligado no menu" : pixels == Vector2Int.zero ? "Fora da vista" : $"{pixels.x} × {pixels.y} px" + (little ? " · sem memória" : ""));
        }

        public void Dispose() {
            _page.Dispose();
            Object.Destroy(_dark);
        }
    }
}
