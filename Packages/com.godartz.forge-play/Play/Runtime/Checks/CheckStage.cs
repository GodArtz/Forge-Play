using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.UIElements;
using Object = UnityEngine.Object;

namespace GodArtz.Forge.Play {
    /// <summary>O painel do provador: um botão por teste e o resultado dele ao lado, em frase, linhas e fotos.</summary>
    internal sealed class CheckStage : IDisposable {
        private const float PageWidth = 1920f, PageHeight = 1060f, Side = 470f, Rows = 9f, RowTall = 47f;
        /// <summary>Longe daqui por este tempo, o boneco vai embora.</summary>
        private const float Away = 11f, Patience = 6f;

        private static readonly Color Good = new Color(0.45f, 0.82f, 0.5f), Look = new Color(1f, 0.76f, 0.32f), Bad = new Color(1f, 0.42f, 0.38f);

        private readonly WalkMode _walk;
        private readonly WallPage _page;
        private readonly Transform _room, _stand;
        private readonly Material _dark;
        private readonly Label[] _marks = new Label[Checks.Count];
        private readonly Label _title, _verdict, _how, _step, _body, _all, _empty;
        private readonly VisualElement _bodyBox;
        private readonly WallPage.Spot[] _picks = new WallPage.Spot[5];
        private readonly (VisualElement box, Label name, Label text, Label mark)[] _rows = new (VisualElement, Label, Label, Label)[(int)Rows];
        private readonly (VisualElement box, VisualElement image, Label name, Label note)[] _shots = new (VisualElement, VisualElement, Label, Label)[5];
        private int _open;
        private CheckReport _shown;
        private bool _fresh = true;
        private float _gone;

        public Checks Checks { get; }
        internal List<GameObject> Panels => _page.Parts;
        /// <summary>O teste aberto no painel.</summary>
        private int Open { set { _open = Mathf.Clamp(value, 0, Checks.Count - 1); _fresh = true; } }

        public CheckStage(WalkMode walk, PlaySession session, Transform parent, Transform room, LabSky sky) {
            _walk = walk;
            _room = room;
            Checks = new Checks(session, sky, parent, room) { Done = test => Open = test };
            _page = new WallPage(parent, "Painel do provador", PageWidth, PageHeight) { Viewer = session.Avatar.transform };
            _dark = new Material(Shader.Find("Standard")) { color = new Color(0.05f, 0.05f, 0.06f) };
            _dark.SetFloat("_Glossiness", 0.1f);

            const float width = 4.6f, height = width * PageHeight / PageWidth;
            _stand = new GameObject("Painel do provador").transform;
            _stand.SetParent(room, false);
            _stand.localPosition = TestRoom.FitPanel;
            _stand.localRotation = Quaternion.Euler(0f, 90f, 0f);
            _page.Show(_stand, "Página", new Rect(0f, 0f, PageWidth, PageHeight), Vector3.zero, new Vector2(width, height), true);
            Box(new Vector3(0f, 0f, 0.05f), new Vector3(width + 0.08f, height + 0.08f, 0.08f));
            foreach (var x in new[] { -1.5f, 1.5f }) Box(new Vector3(x, -TestRoom.FitPanel.y * 0.5f, 0.1f), new Vector3(0.1f, TestRoom.FitPanel.y, 0.06f));

            var root = WallPage.Area(_page.Root, 0f, 0f, PageWidth, PageHeight, WallPage.Back);
            WallPage.Line(root, "Provador", 46f, 30f, 14f, 300f, 64f, FontStyle.Bold);
            for (var i = 0; i < Checks.Count; i++) {
                var k = i;
                var x = 30f;
                var name = _page.Button(root, ref x, Checks.Names[i], Checks.Notes[i] + ". Clique para testar; de novo para refazer", () => Press(k), 92f + i * 118f, Side - 60f, 104f, 34f, () => _open == k);
                name.style.height = 58f;
                _marks[i] = WallPage.Put(name.parent, ScreenUi.Text("", 25f), 8f, 56f, Side - 76f, 40f);
            }
            var at = 30f;
            _all = _page.Button(root, ref at, "", "Os seis testes, um depois do outro, ou parar o que está em andamento", () => { if (Checks.Running >= 0) Checks.Stop(); else Checks.AskAll(); }, 806f, Side - 60f, 100f, 34f);
            _page.Main();
            at = 30f;
            _page.Button(root, ref at, "Tirar o boneco", "O boneco é uma cópia do seu avatar. Os resultados continuam aqui", Checks.Remove, 922f, Side - 60f, 100f, 32f);
            _page.Last.why = () => Checks.HasDoll ? null : "O boneco aparece quando um teste começa";

            _title = WallPage.Line(root, "", 46f, Side, 14f, 800f, 64f, FontStyle.Bold);
            _step = WallPage.Line(root, "", 30f, 1180f, 14f, PageWidth - 1210f, 64f);
            _step.style.unityTextAlign = TextAnchor.MiddleRight;
            _step.style.color = Look;
            _verdict = WallPage.Line(root, "", 40f, Side, 84f, PageWidth - Side - 30f, 56f, FontStyle.Bold);
            _how = WallPage.Line(root, "", 25f, Side, 142f, PageWidth - Side - 30f, 38f);
            _how.style.color = WallPage.Dim;
            for (var i = 0; i < _rows.Length; i++) {
                var box = WallPage.Area(root, Side, 194f + i * RowTall, PageWidth - Side - 30f, RowTall - 5f, new Color(1f, 1f, 1f, 0.045f));
                ScreenUi.Round(box, 8f);
                var mark = WallPage.Line(box, "", 23f, 14f, 0f, 150f, RowTall - 5f, FontStyle.Bold);
                var name = WallPage.Line(box, "", 27f, 170f, 0f, 320f, RowTall - 5f, FontStyle.Bold);
                var text = WallPage.Line(box, "", 27f, 500f, 0f, 910f, RowTall - 5f);
                _rows[i] = (box, name, text, mark);
            }
            for (var i = 0; i < _shots.Length; i++) {
                var k = i;
                var box = WallPage.Area(root, Side + i * 285f, 632f, 270f, 288f, new Color(1f, 1f, 1f, 0.07f));
                ScreenUi.Round(box, 12f);
                var image = WallPage.Area(box, 8f, 8f, 254f, 190f, Color.black);
                ScreenUi.Round(image, 8f);
                image.style.backgroundSize = new BackgroundSize(BackgroundSizeType.Cover);
                var name = WallPage.Put(box, ScreenUi.Text("", 23f, FontStyle.Bold), 4f, 202f, 262f, 40f);
                name.style.whiteSpace = WhiteSpace.NoWrap;
                var note = WallPage.Put(box, ScreenUi.Text("", 23f), 6f, 242f, 258f, 36f);
                note.style.color = WallPage.Dim;
                _shots[i] = (box, image, name, note);
                _page.Add(box, "", () => { if (Checks.Running < 0) Checks[_open]?.shots[k].click?.Invoke(); });
                _page.Last.rest = () => new Color(1f, 1f, 1f, 0.07f);
                _picks[i] = _page.Last;
            }
            _empty = WallPage.Put(root, ScreenUi.Text("", 32f), Side, 420f, PageWidth - Side - 30f, 160f);
            _empty.style.color = WallPage.Dim;
            at = Side;
            _body = _page.Button(root, ref at, "", "Se o corpo escolhido estiver errado, clique para usar outra peça como corpo e refazer", Checks.NextBody, 940f, 900f, 82f, 29f);
            _page.Last.why = () => !Checks.HasDoll ? "Faça o teste primeiro" : Checks.Running >= 0 ? "Espere o teste acabar" : null;
            _bodyBox = _body.parent;
        }

        private void Box(Vector3 at, Vector3 size) {
            var go = GameObject.CreatePrimitive(PrimitiveType.Cube);
            go.name = "Fundo";
            go.transform.SetParent(_stand, false);
            go.transform.localPosition = at;
            go.transform.localScale = size;
            go.GetComponent<Renderer>().sharedMaterial = _dark;
        }

        /// <summary>O primeiro clique abre; aberto, ou ainda sem resultado, começa o teste.</summary>
        private void Press(int test) {
            var here = _open == test;
            Open = test;
            if (here || Checks[test] == null) Checks.Ask(test);
        }

        public string Aim(Ray ray, bool use, bool hold, ref float wheel) {
            var hint = _page.Aim(ray, use, hold, ref wheel);
            return hint == "" ? "Provador" : hint;
        }

        private static string Say(Verdict v) => v switch { Verdict.Good => "BOM", Verdict.Look => "OLHE", Verdict.Bad => "PROBLEMA", _ => "" };
        private static Color Tone(Verdict v) => v switch { Verdict.Good => Good, Verdict.Look => Look, Verdict.Bad => Bad, _ => Color.white };

        public void Tick(Vector3 feet, float dt) {
            var gone = Studio.Inside || Rest.Inside || (_room.TransformPoint(TestRoom.Doll) - feet).magnitude > Away;
            _gone = gone ? _gone + dt : 0f;
            // No estúdio e no quarto o mapa dorme na hora; andando, quem se afasta um pouco ainda pode voltar.
            if (Checks.HasDoll && gone && (Studio.Inside || Rest.Inside || _gone > Patience && Checks.Running < 0)) Checks.Remove();
            Checks.Tick(dt);

            var eye = _walk.View.Camera.transform;
            var seen = !Studio.Inside && !Rest.Inside && (_stand.position - eye.position).sqrMagnitude < 324f && _page.InView(eye);
            _page.Rest(!seen && !_fresh);
            if (!seen && !_fresh || !_page.Tick() && !_fresh) return;
            Paint();
        }

        private void Paint() {
            _fresh = false;
            var busy = Checks.Running;
            for (var i = 0; i < _marks.Length; i++) {
                var r = Checks[i];
                WallPage.Set(_marks[i], busy == i ? "testando…" : Checks.Waits(i) ? "na fila" : r == null ? "ainda não testado" : r.verdict == Verdict.Info ? "sem resultado" : Say(r.verdict));
                _marks[i].style.color = _open == i ? WallPage.Ink : busy == i || Checks.Waits(i) || r == null ? WallPage.Dim : Tone(r.verdict);
            }
            WallPage.Set(_all, busy >= 0 ? "Parar" : "Fazer os seis");
            WallPage.Set(_step, busy >= 0 ? Checks.Step : "");
            WallPage.Show(_bodyBox, _open == 0 && Checks.Body != null);
            WallPage.Set(_body, "Corpo: " + Checks.Body + " · trocar");
            var now = Checks[_open];
            WallPage.Set(_title, Checks.Names[_open]);
            WallPage.Show(_empty, now == null);
            if (now == null) WallPage.Set(_empty, busy == _open ? Checks.Step : Checks.Notes[_open] + ".\nClique no nome do teste para começar.");
            if (now == _shown && now != null) return;
            _shown = now;
            WallPage.Set(_verdict, now == null ? "" : now.verdict == Verdict.Info ? now.title : Say(now.verdict) + " · " + now.title);
            _verdict.style.color = now == null ? Color.white : Tone(now.verdict);
            WallPage.Set(_how, now?.how ?? "");
            for (var i = 0; i < _rows.Length; i++) {
                var on = now != null && i < now.rows.Count;
                WallPage.Show(_rows[i].box, on);
                if (!on) continue;
                var (name, text, verdict) = now.rows[i];
                // O que não cabe é contado na última linha; o pior vem sempre primeiro.
                if (i == _rows.Length - 1 && now.rows.Count > _rows.Length) (name, text, verdict) = ($"e mais {now.rows.Count - i}", "com resultado igual ou melhor que os de cima", Verdict.Info);
                WallPage.Set(_rows[i].name, name);
                WallPage.Set(_rows[i].text, text);
                WallPage.Set(_rows[i].mark, Say(verdict));
                _rows[i].mark.style.color = Tone(verdict);
            }
            for (var i = 0; i < _shots.Length; i++) {
                var on = now != null && i < now.shots.Count;
                WallPage.Show(_shots[i].box, on);
                if (!on) continue;
                _shots[i].image.style.backgroundImage = Background.FromRenderTexture(now.shots[i].image);
                _picks[i].hint = now.shots[i].click != null ? "Pôr o boneco nesta pose, com pontos amarelos onde a roupa entrou" : "Foto do teste: " + now.shots[i].name;
                WallPage.Set(_shots[i].name, now.shots[i].name);
                WallPage.Set(_shots[i].note, now.shots[i].note);
            }
        }

        public void Dispose() {
            Checks.Dispose();
            _page.Dispose();
            Object.Destroy(_dark);
        }
    }
}
