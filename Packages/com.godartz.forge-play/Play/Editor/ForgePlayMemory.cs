using System;
using System.Collections.Generic;
using System.Linq;
using UnityEditor;
using UnityEngine;
using VRC.SDK3.Avatars.Components;
using Control = VRC.SDK3.Avatars.ScriptableObjects.VRCExpressionsMenu.Control;

namespace GodArtz.Forge.Play {
    /// <summary>O que fica guardado neste computador, por avatar: favoritos e o último estado. Nada vai para o projeto.</summary>
    [InitializeOnLoad]
    public static class ForgePlayMemory {
        [Serializable]
        public sealed class Favorite {
            public string name, parameter;
            public float value;
            public int type;
            public string[] sub = Array.Empty<string>();

            public Control ToControl() => new Control {
                name = name, value = value, type = (Control.ControlType)type,
                parameter = new Control.Parameter { name = parameter },
                subParameters = sub.Select(s => new Control.Parameter { name = s }).ToArray()
            };
        }

        [Serializable] private sealed class Value { public string name; public float value; }
        [Serializable] private sealed class State { public List<Value> values = new List<Value>(); }
        [Serializable] private sealed class Favorites { public List<Favorite> items = new List<Favorite>(); }

        private const string Prefix = "GodArtz.Forge.Play.";
        private const string Source = "Último estado";

        public static event Action FavoritesChanged;

        static ForgePlayMemory() => PlaySession.Ending += Save;

        /// <summary>Voltar no próximo Play com os mesmos toggles.</summary>
        public static bool Remember {
            get => EditorPrefs.GetBool(Prefix + "Remember", false);
            set => EditorPrefs.SetBool(Prefix + "Remember", value);
        }

        private static string Key(string what, Component avatar) => $"{Prefix}{what}.{Application.productName}.{avatar.name}";

        private static void Save(PlaySession s) {
            if (!Remember) return;
            var state = new State();
            foreach (var p in s.Params.All)
                if (p.declared && !p.builtin && !p.DrivenByAnimation && !Mathf.Approximately(p.Value, p.defaultValue))
                    state.values.Add(new Value { name = p.name, value = p.Value });
            EditorPrefs.SetString(Key("State", s.Avatar), JsonUtility.ToJson(state));
        }

        public static void Apply(PlaySession s) {
            if (!Remember) return;
            var json = EditorPrefs.GetString(Key("State", s.Avatar), "");
            if (json == "") return;
            foreach (var v in JsonUtility.FromJson<State>(json).values) {
                var p = s.Params.Find(v.name);
                if (p != null && p.declared && !p.builtin) s.Params.Set(p, v.value, Source);
            }
        }

        public static void Forget(VRCAvatarDescriptor avatar) => EditorPrefs.DeleteKey(Key("State", avatar));

        public static List<Favorite> FavoritesOf(Component avatar) {
            var json = EditorPrefs.GetString(Key("Favorites", avatar), "");
            return json == "" ? new List<Favorite>() : JsonUtility.FromJson<Favorites>(json).items;
        }

        /// <summary>Fixa ou solta um item. Devolve false se ele não pode ser fixado (submenu).</summary>
        public static bool ToggleFavorite(Component avatar, Control c) {
            if (c.type == Control.ControlType.SubMenu) return false;
            var f = new Favorite {
                name = MenuNavigator.Clean(c.name), parameter = c.parameter?.name ?? "", value = c.value, type = (int)c.type,
                sub = c.subParameters == null ? Array.Empty<string>() : c.subParameters.Select(x => x?.name ?? "").ToArray()
            };
            var list = FavoritesOf(avatar);
            if (list.RemoveAll(x => Same(x, f)) == 0) list.Add(f);
            EditorPrefs.SetString(Key("Favorites", avatar), JsonUtility.ToJson(new Favorites { items = list }));
            FavoritesChanged?.Invoke();
            return true;
        }

        private static bool Same(Favorite a, Favorite b) =>
            a.type == b.type && a.parameter == b.parameter && Mathf.Approximately(a.value, b.value) && a.sub.SequenceEqual(b.sub);
    }
}
