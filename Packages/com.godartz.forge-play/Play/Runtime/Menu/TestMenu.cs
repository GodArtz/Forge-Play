using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using Control = VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu.Control;
using CType = VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu.Control.ControlType;

namespace GodArtz.Forge.Play {
    /// <summary>Páginas "Test Animations" do menu. São do Forge: não existem no menu do avatar nem ocupam lugar nele.</summary>
    internal sealed class TestMenu {
        private const string PickFirst = "Escolha um movimento em Anims";
        private readonly PlaySession _session;
        private ClipPreview Clips => _session.Clips;

        public TestMenu(PlaySession session) => _session = session;

        private static SystemItem Item(string name, Glyph g, CType type, string icon = null) {
            var art = icon != null ? TestLibrary.Icon(icon) : null;
            return new SystemItem { name = name, type = type, local = true, icon = art, glyph = art != null ? Glyph.None : g };
        }

        private static SystemItem Page(string name, Glyph g, Func<IReadOnlyList<Control>> page, string icon = null) {
            var i = Item(name, g, CType.SubMenu, icon);
            i.page = page;
            return i;
        }

        private static SystemItem Do(string name, Glyph g, Action run) {
            var i = Item(name, g, CType.Button);
            i.run = run;
            return i;
        }

        private SystemItem WhilePlaying(SystemItem i) {
            i.why = () => Clips.Active ? null : PickFirst;
            return i;
        }

        public SystemItem Entry() {
            var e = Page("Test Animations", Glyph.Clip, Root);
            e.tag = "TESTE";
            return e;
        }

        private IReadOnlyList<Control> Root() {
            if (!TestLibrary.Found) return new Control[] { Do("Localizar\npasta", Glyph.Folder, () => TestLibrary.Ask?.Invoke()), Credits() };
            var pause = Item("Pausar", Glyph.Pause, CType.Toggle);
            pause.on = () => Clips.Paused;
            pause.run = () => Clips.SetPaused(!Clips.Paused);
            return new Control[] {
                Page("Anims", Glyph.Clip, Anims, "radialanim2.png"), Speed(), WhilePlaying(pause),
                WhilePlaying(Do("Parar", Glyph.Stop, Clips.Stop)), Page("Linha do\ntempo", Glyph.Timer, Timeline), Credits()
            };
        }

        private IReadOnlyList<Control> Anims() {
            var all = new List<Control>();
            foreach (var clip in TestLibrary.Clips) {
                var c = clip;
                var i = Item(c.name, Glyph.Clip, CType.Toggle, c.icon);
                i.on = () => Clips.Current == c;
                i.run = () => Clips.Toggle(c);
                i.why = () => Clips.WhyNot(c);
                all.Add(i);
            }
            return all;
        }

        /// <summary>O topo é a pausa; para a direita avança, para a esquerda volta no tempo.</summary>
        private SystemItem Speed() {
            var i = Item("Speed +\nReverse", Glyph.Turn, CType.RadialPuppet, "radialanim5.png");
            i.centered = true;
            i.marks = new[] { "0", "1×", "2×", "−1×" };
            i.get = () => Clips.Speed / (2f * ClipPreview.MaxSpeed) + 0.5f;
            i.set = v => {
                var speed = (v - 0.5f) * 2f * ClipPreview.MaxSpeed;
                // Para no zero e na velocidade normal sem precisar acertar o ponto.
                foreach (var stop in new[] { 0f, 1f, -1f }) if (Mathf.Abs(speed - stop) < 0.08f) speed = stop;
                Clips.SetSpeed(speed);
            };
            i.text = _ => ClipPreview.SpeedText(Clips.Speed);
            return i;
        }

        private IReadOnlyList<Control> Timeline() {
            var time = Item("Tempo", Glyph.Timer, CType.RadialPuppet);
            time.get = () => Clips.Length > 0f ? Clips.Time / Clips.Length : 0f;
            time.set = v => Clips.Seek(v * Clips.Length);
            time.text = _ => Clips.Active ? Clips.Time.ToString("0.0", CultureInfo.InvariantCulture) + " s" : "-";
            var loop = Item("Repetir", Glyph.Loop, CType.Toggle);
            loop.on = () => Clips.Loop;
            loop.run = () => Clips.Loop = !Clips.Loop;
            return new Control[] {
                WhilePlaying(time), WhilePlaying(Do("Quadro +", Glyph.Right, () => Clips.Step(1))), loop,
                Do("Reiniciar\nfísica", Glyph.Reset, Clips.ResetPhysics), WhilePlaying(Do("Quadro −", Glyph.Left, () => Clips.Step(-1)))
            };
        }

        private static SystemItem Credits() => Page("Credits", Glyph.Info, () => new Control[] {
            Name("Catwalk by\nMixamo", "radialanim8.png"), Name("Controller by\nFara", "fara logo radial icon.png"), Name("Mocap and Icons\nby Kuda", "radialanim7.png")
        }, "radial credits.png");

        private static SystemItem Name(string text, string icon) {
            var i = Item(text, Glyph.Person, CType.Button, icon);
            i.run = () => { };
            return i;
        }
    }
}
