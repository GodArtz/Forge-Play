using System;
using System.Collections.Generic;
using System.Linq;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Desfazer tudo e Confirmar. O ponto de volta é o estúdio como estava ao entrar, no último preset ou no último Confirmar.
    /// </summary>
    public sealed partial class StudioModel {
        /// <summary>O estúdio inteiro num momento, para voltar a ele quantas vezes for preciso.</summary>
        private sealed class Point {
            private readonly Before _all;
            private readonly Action _poses;
            private readonly List<(CastMember who, HumanBodyBones[] bones, Vector3[] turns)> _cast;
            private readonly Montage _text;
            private readonly PhotoMix _mix, _rolled;
            private readonly Before _back;
            private readonly string _rest;
            private string _sheet;
            public string finish;
            public Action camera;

            /// <param name="clean">Null: o acabamento de agora. No ponto de um preset, só o que estava confirmado.</param>
            public Point(StudioModel m, string clean = null) {
                finish = clean ?? JsonUtility.ToJson(Finish.Now);
                _all = new Before(m);
                _poses = m.KeepAll();
                camera = m.Camera.Keep();
                _cast = m._cast.Where(c => c.Present).Select(c => { var held = c.copy.Pose.Held.ToArray(); return (c, held, Array.ConvertAll(held, c.copy.Pose.TurnOf)); }).ToList();
                _text = m.Take();
                _text.finish = finish;
                (_mix, _rolled, _back) = (m.Mix, m._rolled, m._before);
                (_rest, _sheet) = (Rest(m), Sheet);
            }

            private static string Sheet => Thumb.Snapshot() + Thumb.On;
            /// <summary>Ninguém mexeu nas peças desde então.</summary>
            public bool SameSheet => _sheet == Sheet;
            /// <summary>O Forge ajeitou as peças sozinho: isso não é uma edição sua por confirmar.</summary>
            public void Settle() {
                _sheet = Sheet;
                _all.thumb = _text.thumb = Thumb.Snapshot();
            }

            private static string Rest(StudioModel m) {
                var t = string.Join("|", m._cast.Where(c => c.Present).Select(c => $"{c.number}:{c.move?.name}:{(c.twist == null ? 0 : c.twist.GetHashCode())}:{c.card?.title}:{c.cardAmount:0.00}:{c.gaze}:{c.look}:{c.follow:0.00}:{c.flip}:{c.amount[0]:0.00}:{c.amount[1]:0.00}:{Array.IndexOf(HandShape.All, c.hands[0])}:{Array.IndexOf(HandShape.All, c.hands[1])}:{m.PlaceOf(c)}:" +
                    string.Join(",", c.shapes.Where(s => s.on).Select(s => s.name + s.value.ToString("0"))) + ":" + string.Join(",", c.copy.Pose.Held.Select(b => b + c.copy.Pose.TurnOf(b).ToString("0")))));
                // A frente do cenário a própria câmera acha, um instante depois.
                var look = System.Text.RegularExpressions.Regex.Replace(JsonUtility.ToJson(Studio.Look), "\"face\":[^,}]*", "");
                return t + "|" + look + Skies.Now.own;
            }

            /// <summary>Nada mudou desde então.</summary>
            public bool Same(StudioModel m) => finish == JsonUtility.ToJson(Finish.Now) && m.Camera.Marks == cameraMarks && SameSheet && Rest(m) == _rest;
            public string cameraMarks;

            /// <returns>As cópias tiveram de ser feitas de novo.</returns>
            public bool Restore(StudioModel m) {
                m._later.Clear();
                // Uma cópia apagada não volta sozinha: monta de novo pelo texto.
                var again = _cast.Any(c => !c.who.Present);
                if (again) m.Load(_text);
                else {
                    _all.Restore(m);
                    _poses();
                    foreach (var (who, bones, turns) in _cast) {
                        if (who.copy.Pose.Active) who.copy.Pose.ReleaseAll();
                        if (bones.Length > 0) m._later.Add((UnityEngine.Time.unscaledTime + 1f, () => {
                            if (!who.Present) return;
                            for (var i = 0; i < bones.Length; i++) who.copy.Pose.Turn(bones[i], turns[i]);
                            who.Stir();
                        }));
                    }
                    camera();
                }
                Finish.Now = JsonUtility.FromJson<PhotoFinish>(finish) ?? new PhotoFinish();
                (m.Mix, m._rolled, m._before) = (_mix, _rolled, _back);
                m._develop = -1f;
                m.Changed();
                return again;
            }
        }

        // Null: como ao entrar, sem nada.
        private Point _base;
        /// <summary>O que foi confirmado e os presets mantêm.</summary>
        private string _keptFinish = "";

        private Vector3 PlaceOf(CastMember c) => Studio.Spinning ? Vector3.zero : Round(c.Body.position - _middle()) + Vector3.up * Mathf.Round(c.Body.eulerAngles.y);
        private static Vector3 Round(Vector3 v) => new Vector3(Mathf.Round(v.x * 50f), Mathf.Round(v.y * 50f), Mathf.Round(v.z * 50f)) / 50f;

        private void SetBase(string clean = null) {
            var p = _base = new Point(this, clean) { cameraMarks = Camera.Marks };
            // O ângulo de um preset ainda procura o lugar por um instante.
            _later.Add((UnityEngine.Time.unscaledTime + 1.6f, () => { if (_base == p && Camera.Untouched) { p.camera = Camera.Keep(); p.cameraMarks = Camera.Marks; } }));
        }

        private float _askedAt = -1f;
        private bool _pending;
        /// <summary>Há edição que ainda não foi confirmada.</summary>
        public bool Pending {
            get {
                if (UnityEngine.Time.unscaledTime - _askedAt < 0.5f && UnityEngine.Time.unscaledTime >= _askedAt) return _pending;
                _askedAt = UnityEngine.Time.unscaledTime;
                return _pending = Differs;
            }
        }
        private bool Differs => Studio.Inside && !Edit.Peeking && (_base == null ? Used || Camera.Marks != Camera.FreshMarks : !Drifting && !_base.Same(this));

        /// <summary>O que se vê agora vira o ponto de volta. Filtro e ícones confirmados continuam ao trocar de preset.</summary>
        public void Confirm() {
            if (!Studio.Inside) { Say("Entre no estúdio primeiro"); return; }
            Edit.EndPeek();
            _askedAt = -1f;
            Thumb.KeepMine();
            _keptFinish = JsonUtility.ToJson(Finish.Now);
            SetBase();
            Say("Confirmado. Desfazer tudo volta para cá, e os presets mantêm o seu filtro e os seus ícones");
        }

        /// <summary>Volta ao último ponto: Confirmar, preset ou a entrada no estúdio. Desfazer traz a edição de volta.</summary>
        public void UndoAll() {
            if (!Studio.Inside) { Say("Entre no estúdio primeiro"); return; }
            Edit.EndPeek();
            if (!Differs) { Say("Nada para desfazer: está como no último ponto"); return; }
            Edit.Mark(EditPart.All);
            _askedAt = -1f;
            if (_base == null) {
                Clean();
                Say("Tudo desfeito: estúdio como ao entrar. Desfazer traz de volta");
            } else {
                var clean = _base.finish;
                if (_base.Restore(this)) SetBase(clean);
                Say((Mix != null ? $"Tudo desfeito: volta ao preset {Mix.name}" : "Tudo desfeito: volta ao que você confirmou") + ". Desfazer traz de volta");
            }
        }

        /// <summary>O estúdio inteiro como está, com a base de agora.</summary>
        internal Action KeepEverything() {
            var (p, was, kept) = (new Point(this), _base, _keptFinish);
            return () => {
                p.Restore(this);
                (_base, _keptFinish) = (was, kept);
                _askedAt = -1f;
            };
        }

        /// <summary>Antes de um preset novo: o acabamento que não foi confirmado sai.</summary>
        private bool DropLoose() {
            var loose = JsonUtility.ToJson(Finish.Now) != (_keptFinish == "" ? JsonUtility.ToJson(new PhotoFinish()) : _keptFinish);
            Finish.Now = _keptFinish == "" ? new PhotoFinish() : JsonUtility.FromJson<PhotoFinish>(_keptFinish);
            return loose;
        }
    }
}
