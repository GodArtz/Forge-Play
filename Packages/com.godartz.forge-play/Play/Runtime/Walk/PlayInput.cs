using System;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>O que o jogador apertou neste quadro. Teclas do VRChat no computador.</summary>
    public struct PlayInput {
        public Vector2 move, look;
        /// <summary>Cursor do menu radial, que anda com o mouse preso, como no jogo.</summary>
        public Vector2 cursor;
        public bool click, back;
        public float zoom;
        public bool run, jump, crouch, prone;
        /// <summary>Alterna entre primeira e terceira pessoa.</summary>
        public bool view;
        public bool menu, hand, afk, mirror, help, mute;
        /// <summary>O apertado: um toque cria a cópia que imita, dois a param, três apagam todas, segurar cria outra. Com Shift, apertado agora: a cópia remota.</summary>
        public bool copies, others;
        /// <summary>A cópia do menu, ou a mais próxima, para ou entra em loop.</summary>
        public bool copyLoop;
        /// <summary>Refaz a pose, enquanto se mexe nos ossos. Desfazer é a mesma tecla de deitar.</summary>
        public bool redo;
        /// <summary>Liga e desliga os ossos na tela.</summary>
        public bool bones;
        /// <summary>Liga e desliga a marcação da física.</summary>
        public bool sway;
        /// <summary>Abre e fecha o painel de atalho; nos óculos, o analógico direito.</summary>
        public bool panel;
        public Vector2 stick;
        /// <summary>Volta ao centro do mapa.</summary>
        public bool home;
        /// <summary>O primeiro liga e desliga o espelho facial; o segundo troca o tamanho dele.</summary>
        public bool face, faceNext;
        /// <summary>Esc: fecha o que está aberto ou, sem nada aberto, solta o mouse e mostra as teclas.</summary>
        public bool escape;
        /// <summary>Apaga a peça escolhida na foto do estúdio.</summary>
        public bool erase;
        /// <summary>Tab: um toque abre o painel principal; segurado, solta o cursor em primeira pessoa e gira a câmera em terceira.</summary>
        public bool tab;
        /// <summary>Botão esquerdo segurado (puxar) e apertado agora (usar); direito fixa o que está puxado.</summary>
        public bool hold, use, pin;
        /// <summary>Com a câmera de fotos aberta: botão direito segurado anda com o avatar, roda apertada voa com a câmera. Fechada, a roda apertada move as mãos.</summary>
        public bool walk, fly;
        /// <summary>Subir e descer voando.</summary>
        public float lift;
        /// <summary>Clique com o cursor solto, e onde ele está em pixels da tela.</summary>
        public bool press;
        public Vector2 pointer;
        /// <summary>Letras digitadas neste quadro e o pedido de colar. Só valem enquanto se escreve um link.</summary>
        public string typed;
        public bool paste, copy;
        /// <summary>Gesto pedido + 1; 0 = nenhum.</summary>
        public int leftGesture, rightGesture;

        public const string PanelText = "painel: lugar, luz, sons";
        /// <summary>Tecla e função, por assunto.</summary>
        public static (string title, string[][] keys)[] Groups => new[] {
            ("Andar", new[] {
                new[] { "WASD", "andar" }, new[] { "Shift", "correr" }, new[] { "Espaço", "pular" }, new[] { "C / Z", "agachar / deitar" },
                new[] { "Home", "respawn: volta à entrada" }, new[] { "End", "AFK" }
            }),
            ("Menus", new[] {
                new[] { Quick.Main, PanelText }, new[] { "R", "menu radial" }, new[] { "Tab (segurar)", "cursor ou girar câmera" },
                new[] { "Painéis", "mire e clique; a roda ajusta" }, new[] { "H", "esconder os painéis" }, new[] { "Esc", "esta lista" }
            }),
            ("Câmera e espelhos", new[] {
                new[] { "F5", "primeira / terceira pessoa" }, new[] { "Roda", "distância da câmera" }, new[] { "M / N", "espelho pessoal / facial" },
                new[] { "F4", "tamanho do espelho facial" }, new[] { "Espelhos", "botões ao lado: modo, resolução" }
            }),
            ("Mãos e gestos", new[] {
                new[] { "Shift + F1–F8", "gestos, o Shift de cada mão" }, new[] { "Clique", "puxar, tocar, sentar, pegar" }, new[] { "G", "modo mão (cursor solto)" },
                new[] { "Roda + mouse", "mover as mãos" }, new[] { "B", "ossos: mexer na pose" }, new[] { "Shift + B", "física: ver, puxar e testar" }, new[] { "V", "microfone (mudo)" }
            }),
            ("Cópias do avatar", new[] {
                new[] { "O", "cópia que imita você" }, new[] { "O O", "a cópia para onde está" }, new[] { "O O O", "apagar todas as cópias" }, new[] { "O (segurar)", "criar outra cópia" },
                new[] { "P", "mais próxima: parada / loop" }, new[] { "Shift + O", "cópia remota" }, new[] { "Menu na cópia", "R, Expressions, Quick Actions" }
            }),
            ("Com a câmera de fotos aberta", new[] {
                new[] { "Botão direito", "anda com o avatar" }, new[] { "Roda apertada", "voa com a câmera" }, new[] { "Q / E", "voando: descer / subir" }
            })
        };

        /// <summary>Troca o teclado por comandos próprios (testes automáticos).</summary>
        public static Func<PlayInput> Override;

        /// <summary>O mouse é do jogo: escondido e movendo a câmera ou o cursor do menu.</summary>
        public static bool Locked { get; private set; }

        /// <summary>Movimento do mouse desde o quadro anterior, medido por quem o prende. Sem isso vale a trava do Unity.</summary>
        public static Func<Vector2> Mouse;

        /// <param name="menuOpen">Com o menu aberto o mouse move o cursor dele, mas as teclas continuam valendo.</param>
        /// <param name="free">O cursor está solto de propósito.</param>
        public static PlayInput Read(bool menuOpen, bool free) {
            if (Override != null) return Override();
            var i = new PlayInput();
#if ENABLE_LEGACY_INPUT_MANAGER
            i.pointer = Input.mousePosition;
            var inside = i.pointer.x >= 0 && i.pointer.y >= 0 && i.pointer.x < Screen.width && i.pointer.y < Screen.height;
            i.help = Input.GetKeyDown(KeyCode.H);
            i.escape = Input.GetKeyDown(KeyCode.Escape);
            i.erase = Input.GetKeyDown(KeyCode.Delete);
            i.typed = Input.inputString;
            var ctrl = Input.GetKey(KeyCode.LeftControl) || Input.GetKey(KeyCode.RightControl);
            i.paste = ctrl && Input.GetKeyDown(KeyCode.V);
            i.copy = ctrl && Input.GetKeyDown(KeyCode.C);
            if (!Locked && !free) {
                // O clique na aba Game prende o mouse de novo; fora dela ele é do editor.
                i.press = inside && Input.GetMouseButtonDown(0);
                return i;
            }
            i.move = new Vector2(Axis(KeyCode.D, KeyCode.A), Axis(KeyCode.W, KeyCode.S));
            bool left = Input.GetKey(KeyCode.LeftShift), right = Input.GetKey(KeyCode.RightShift);
            i.run = left || right;
            i.jump = Input.GetKeyDown(KeyCode.Space);
            i.crouch = Input.GetKeyDown(KeyCode.C);
            i.prone = Input.GetKeyDown(KeyCode.Z);
            i.mute = Input.GetKeyDown(KeyCode.V);
            i.redo = Input.GetKeyDown(KeyCode.Y);
            i.bones = !i.run && Input.GetKeyDown(KeyCode.B);
            i.sway = i.run && Input.GetKeyDown(KeyCode.B);
            i.panel = !ctrl && Input.GetKeyDown(Quick.Code);
            // Alt+Tab é do Windows.
            i.tab = Input.GetKey(KeyCode.Tab) && !Input.GetKey(KeyCode.LeftAlt) && !Input.GetKey(KeyCode.RightAlt);
            i.menu = Input.GetKeyDown(KeyCode.R);
            i.hand = !menuOpen && Input.GetKeyDown(KeyCode.G);
            i.afk = Input.GetKeyDown(KeyCode.End);
            i.home = Input.GetKeyDown(KeyCode.Home);
            i.mirror = Input.GetKeyDown(KeyCode.M);
            i.face = Input.GetKeyDown(KeyCode.N);
            i.others = i.run && Input.GetKeyDown(KeyCode.O);
            i.copies = !i.run && Input.GetKey(KeyCode.O);
            i.copyLoop = Input.GetKeyDown(KeyCode.P);
            // Com Shift as mesmas teclas são gestos.
            if (!i.run) {
                i.faceNext = Input.GetKeyDown(KeyCode.F4);
                i.view = Input.GetKeyDown(KeyCode.F5);
            }
            for (var g = 0; g < 8; g++) {
                if (!Input.GetKeyDown(KeyCode.F1 + g)) continue;
                if (left) i.leftGesture = g + 1;
                if (right) i.rightGesture = g + 1;
            }
            i.press = free && inside && Input.GetMouseButtonDown(0);
            var mouse = free ? Vector2.zero : Mouse != null ? Mouse() : new Vector2(Input.GetAxisRaw("Mouse X"), Input.GetAxisRaw("Mouse Y"));
            if (menuOpen) {
                i.cursor = mouse;
                i.click = !free && Input.GetMouseButtonDown(0);
                i.back = Input.GetMouseButtonDown(1);
                return i;
            }
            i.look = mouse;
            i.zoom = Input.mouseScrollDelta.y;
            i.hold = Input.GetMouseButton(0);
            i.walk = Input.GetMouseButton(1);
            i.fly = Input.GetMouseButton(2);
            i.lift = Axis(KeyCode.E, KeyCode.Q);
            i.use = Input.GetMouseButtonDown(0);
            i.pin = Input.GetMouseButtonDown(1);
#endif
            return i;
        }

        /// <summary>Só o mouse: com um campo de texto aberto nenhuma tecla anda, pula ou abre menu.</summary>
        public PlayInput MouseOnly() => new PlayInput { look = look, zoom = zoom, hold = hold, use = use, press = press, pointer = pointer };

        /// <summary>Clique dentro da tela do jogo, com o teste ainda no modo de gestos.</summary>
        public static bool ClickedGame() {
#if ENABLE_LEGACY_INPUT_MANAGER
            if (Override != null || !Input.GetMouseButtonDown(0)) return false;
            var p = Input.mousePosition;
            return p.x >= 0 && p.y >= 0 && p.x < Screen.width && p.y < Screen.height;
#else
            return false;
#endif
        }

        public static void SetLock(bool on) {
            if (Override != null) return;
            Locked = on;
            Cursor.lockState = on && Mouse == null ? CursorLockMode.Locked : CursorLockMode.None;
            Cursor.visible = !on;
        }

#if ENABLE_LEGACY_INPUT_MANAGER
        private static float Axis(KeyCode plus, KeyCode minus) => (Input.GetKey(plus) ? 1f : 0f) - (Input.GetKey(minus) ? 1f : 0f);
#endif
    }
}
