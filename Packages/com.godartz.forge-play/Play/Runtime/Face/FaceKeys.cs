using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using UnityEngine;
using Key = VRC.SDK3.Avatars.Components.VRCAvatarDescriptor.FaceTrackingKey;

namespace GodArtz.Forge.Play {
    public enum FaceArea { Eyes, Brows, Nose, Cheeks, Jaw, Mouth, Tongue }

    /// <summary>
    /// O rosto é uma lista de valores de 0 a 1, um para cada chave de Face Tracking do SDK.
    /// Os dois métodos partem dela: o descritor liga cada chave a um blendshape, e os parâmetros v2 são contas sobre as chaves.
    /// </summary>
    internal static class FaceKeys {
        public static readonly int Count = (int)Key.Max;
        public static readonly string[] Names = Enumerable.Range(0, Count).Select(i => ((Key)i).ToString()).ToArray();
        public static readonly Color[] AreaColors = {
            new Color32(0x4F, 0xC3, 0xF7, 0xFF), new Color32(0xFF, 0xB7, 0x4D, 0xFF), new Color32(0xAE, 0xD5, 0x81, 0xFF), new Color32(0xF4, 0x8F, 0xB1, 0xFF),
            new Color32(0xFF, 0x8A, 0x65, 0xFF), new Color32(0xE5, 0x39, 0x35, 0xFF), new Color32(0xBA, 0x68, 0xC8, 0xFF)
        };

        private static float V(float[] f, Key k) => f[(int)k];
        private static float V(float[] f, string name) {
            var i = Array.IndexOf(Names, name);
            return i < 0 ? 0f : f[i];
        }

        private static float Most(float[] f, int[] keys) {
            var most = 0f;
            foreach (var k in keys) most = Mathf.Max(most, f[k]);
            return most;
        }

        // Contas dos parâmetros --------------------------------------------------------

        /// <summary>Contas com lado: o nome recebe Left ou Right, e sem lado vale a média dos dois.</summary>
        private static readonly Dictionary<string, Func<float[], string, float>> Sided = new Dictionary<string, Func<float[], string, float>> {
            ["EyeLid"] = (f, s) => 0.75f * (1f - V(f, "EyeClosed" + s)) + 0.25f * V(f, "EyeWide" + s) * (1f - V(f, "EyeClosed" + s)),
            ["EyeOpen"] = (f, s) => 1f - V(f, "EyeClosed" + s),
            ["EyeOpenness"] = (f, s) => 1f - V(f, "EyeClosed" + s),
            ["PupilDiameter"] = (f, s) => 0.5f + 0.5f * (V(f, "EyeDilation" + s) - V(f, "EyeConstrict" + s)),
            ["PupilDilation"] = (f, s) => 0.5f + 0.5f * (V(f, "EyeDilation" + s) - V(f, "EyeConstrict" + s)),
            ["BrowUp"] = BrowUp,
            ["BrowDown"] = BrowDown,
            ["BrowExpression"] = (f, s) => BrowUp(f, s) - BrowDown(f, s),
            ["CheekPuffSuck"] = (f, s) => V(f, "CheekPuff" + s) - V(f, "CheekSuck" + s),
            ["MouthSmile"] = Smile,
            ["MouthSad"] = Sad,
            ["SmileFrown"] = (f, s) => Smile(f, s) - V(f, "MouthFrown" + s),
            ["SmileSad"] = (f, s) => Smile(f, s) - Sad(f, s),
            ["MouthTightenerStretch"] = (f, s) => V(f, "MouthTightener" + s) - V(f, "MouthStretch" + s)
        };

        private static readonly Dictionary<string, Func<float[], float>> Plain = new Dictionary<string, Func<float[], float>> {
            ["EyeLeftX"] = f => V(f, Key.EyeLookInLeft) - V(f, Key.EyeLookOutLeft),
            ["EyeRightX"] = f => V(f, Key.EyeLookOutRight) - V(f, Key.EyeLookInRight),
            ["EyeX"] = f => 0.5f * (V(f, Key.EyeLookInLeft) - V(f, Key.EyeLookOutLeft) + V(f, Key.EyeLookOutRight) - V(f, Key.EyeLookInRight)),
            ["EyeLeftY"] = f => V(f, Key.EyeLookUpLeft) - V(f, Key.EyeLookDownLeft),
            ["EyeRightY"] = f => V(f, Key.EyeLookUpRight) - V(f, Key.EyeLookDownRight),
            ["EyeY"] = f => 0.5f * (V(f, Key.EyeLookUpLeft) - V(f, Key.EyeLookDownLeft) + V(f, Key.EyeLookUpRight) - V(f, Key.EyeLookDownRight)),
            ["JawX"] = f => V(f, Key.JawRight) - V(f, Key.JawLeft),
            ["JawZ"] = f => V(f, Key.JawForward) - V(f, Key.JawBackward),
            ["MouthX"] = f => 0.5f * (V(f, Key.MouthUpperRight) + V(f, Key.MouthLowerRight) - V(f, Key.MouthUpperLeft) - V(f, Key.MouthLowerLeft)),
            ["MouthUpperX"] = f => V(f, Key.MouthUpperRight) - V(f, Key.MouthUpperLeft),
            ["MouthLowerX"] = f => V(f, Key.MouthLowerRight) - V(f, Key.MouthLowerLeft),
            ["MouthOpen"] = f => 0.25f * (V(f, Key.MouthUpperUpRight) + V(f, Key.MouthUpperUpLeft) + V(f, Key.MouthLowerDownRight) + V(f, Key.MouthLowerDownLeft)),
            ["TongueX"] = f => V(f, Key.TongueRight) - V(f, Key.TongueLeft),
            ["TongueY"] = f => V(f, Key.TongueUp) - V(f, Key.TongueDown),
            ["TongueArchY"] = f => V(f, Key.TongueCurlUp) - V(f, Key.TongueBendDown),
            ["TongueShape"] = f => V(f, Key.TongueFlat) - V(f, Key.TongueSquish)
        };

        private static float BrowUp(float[] f, string s) => Mathf.Max(V(f, "BrowInnerUp" + s), V(f, "BrowOuterUp" + s));
        private static float BrowDown(float[] f, string s) => Mathf.Max(V(f, "BrowLowerer" + s), V(f, "BrowPinch" + s));
        private static float Smile(float[] f, string s) => Mathf.Max(V(f, "MouthCornerPull" + s), V(f, "MouthCornerSlant" + s));
        private static float Sad(float[] f, string s) => Mathf.Max(V(f, "MouthFrown" + s), V(f, "MouthStretch" + s));

        /// <summary>A conta de um parâmetro v2, pelo nome sem o prefixo. Null: nome desconhecido.</summary>
        public static Func<float[], float> Formula(string name) {
            if (Plain.TryGetValue(name, out var plain)) return plain;
            if (Sided.TryGetValue(name, out var both)) return f => 0.5f * (both(f, "Left") + both(f, "Right"));
            foreach (var side in new[] { "Left", "Right" })
                if (name.EndsWith(side, StringComparison.Ordinal) && Sided.TryGetValue(name.Substring(0, name.Length - side.Length), out var one)) return f => one(f, side);
            var keys = Find(name);
            return keys.Length == 0 ? null : f => Most(f, keys);
        }

        /// <summary>A chave com esse nome, ou todas as que começam com ele: "LipPucker" são as quatro partes do bico.</summary>
        public static int[] Find(string name) {
            if (name == "EyeLookRight") return new[] { (int)Key.EyeLookOutRight, (int)Key.EyeLookInLeft };
            if (name == "EyeLookLeft") return new[] { (int)Key.EyeLookInRight, (int)Key.EyeLookOutLeft };
            var exact = Array.IndexOf(Names, name);
            if (exact >= 0) return new[] { exact };
            return Enumerable.Range(0, Count).Where(i => Names[i].StartsWith(name, StringComparison.Ordinal)).ToArray();
        }

        public static FaceArea AreaOf(string name) {
            if (Has("Tongue")) return FaceArea.Tongue;
            if (Has("Brow")) return FaceArea.Brows;
            if (Has("Eye") || Has("Pupil")) return FaceArea.Eyes;
            if (Has("Nose") || Has("Nasal")) return FaceArea.Nose;
            if (Has("Cheek")) return FaceArea.Cheeks;
            return Has("Jaw") ? FaceArea.Jaw : FaceArea.Mouth;

            bool Has(string part) => name.IndexOf(part, StringComparison.OrdinalIgnoreCase) >= 0;
        }

        // Nomes de blendshape ----------------------------------------------------------

        // Nomes do ARKit que não batem com os do SDK.
        private static readonly string[] Others = {
            "eyeBlink", "eyeLookIn", "eyeLookOut", "browDown", "browInnerUp", "browOuterUp", "mouthClose", "mouthFunnel", "mouthPucker", "mouthLeft", "mouthRight",
            "mouthRollLower", "mouthRollUpper", "mouthShrugLower", "mouthShrugUpper", "mouthSmile", "mouthFrown", "cheekPuff", "cheekSuck", "tongueOut"
        };
        private static readonly HashSet<string> Known = new HashSet<string>(Names.Concat(Others).Select(n => Core(n, out _)));

        /// <summary>O nome sem lado, números e símbolos, para "Eye_Left_Dilation" e "EyeDilationLeft" serem o mesmo.</summary>
        public static string Core(string name, out string side) {
            var letters = new string(name.Where(char.IsLetter).ToArray()).ToLowerInvariant();
            side = null;
            // Mandíbula, boca e língua para um lado: ali o lado é o próprio movimento.
            if (letters == "jawleft" || letters == "jawright" || letters == "mouthleft" || letters == "mouthright" || letters == "tongueleft" || letters == "tongueright") return letters;
            foreach (var s in new[] { "left", "right" }) {
                var at = letters.LastIndexOf(s, StringComparison.Ordinal);
                if (at < 0) continue;
                side = s;
                return letters.Remove(at, s.Length);
            }
            return letters;
        }

        public static bool IsFaceShape(string name) => Known.Contains(Core(name, out _));

        // Receitas ---------------------------------------------------------------------

        /// <summary>
        /// "MouthCornerPull + CheekSquint:.5": antes do sinal, o que a expressão precisa que o avatar tenha; depois, o que ajuda se existir.
        /// </summary>
        public static FaceStep Step(string title, string recipe, float hold = 0.5f) {
            var s = new FaceStep { title = title, hold = hold, face = new float[Count] };
            var parts = recipe.Split('+');
            for (var i = 0; i < parts.Length; i++)
                foreach (var word in parts[i].Split(new[] { ' ' }, StringSplitOptions.RemoveEmptyEntries)) {
                    var pair = word.Split(':');
                    var value = pair.Length > 1 ? float.Parse(pair[1], CultureInfo.InvariantCulture) : 1f;
                    var keys = Find(pair[0]);
                    if (keys.Length == 0) Debug.LogError("[GodArtz Forge] Chave de rosto desconhecida: " + pair[0]);
                    foreach (var k in keys) s.face[k] = value;
                    if (i == 0) s.needs.Add(keys);
                }
            return s;
        }
    }

    /// <summary>Uma parada da demonstração ou um cartão de expressão.</summary>
    public sealed class FaceStep {
        public string title;
        internal float hold;
        internal float[] face;
        internal readonly List<int[]> needs = new List<int[]>();
        /// <summary>Parâmetro que o Forge não conhece: vai de zero a um sozinho.</summary>
        internal FaceChannel extra;
        /// <summary>É uma expressão inteira, e não um movimento só.</summary>
        public bool IsCard { get; internal set; }
    }

    internal static class FaceSteps {
        /// <summary>Um movimento por vez, dos olhos à língua.</summary>
        public static readonly FaceStep[] Moves = {
            FaceKeys.Step("Piscar", "EyeClosed", 0.25f), FaceKeys.Step("Olho esquerdo fechado", "EyeClosedLeft", 0.3f), FaceKeys.Step("Olho direito fechado", "EyeClosedRight", 0.3f),
            FaceKeys.Step("Olhos arregalados", "EyeWide"), FaceKeys.Step("Olhos apertados", "EyeSquint"),
            FaceKeys.Step("Olhar para a direita", "EyeLookRight"), FaceKeys.Step("Olhar para a esquerda", "EyeLookLeft"), FaceKeys.Step("Olhar para cima", "EyeLookUp"), FaceKeys.Step("Olhar para baixo", "EyeLookDown"),
            FaceKeys.Step("Pupilas grandes", "EyeDilation"), FaceKeys.Step("Pupilas pequenas", "EyeConstrict"),
            FaceKeys.Step("Sobrancelhas para cima", "BrowOuterUp BrowInnerUp"), FaceKeys.Step("Sobrancelha esquerda", "BrowOuterUpLeft + BrowInnerUpLeft BrowLowererRight:.6"),
            FaceKeys.Step("Sobrancelha direita", "BrowOuterUpRight + BrowInnerUpRight BrowLowererLeft:.6"), FaceKeys.Step("Sobrancelhas para baixo", "BrowLowerer + BrowPinch"),
            FaceKeys.Step("Nariz franzido", "NoseSneer"), FaceKeys.Step("Narinas abertas", "NasalDilation"), FaceKeys.Step("Narinas fechadas", "NasalConstrict"),
            FaceKeys.Step("Bochechas levantadas", "CheekSquint"), FaceKeys.Step("Bochechas cheias", "CheekPuff"), FaceKeys.Step("Bochechas sugadas", "CheekSuck"),
            FaceKeys.Step("Boca aberta", "JawOpen"), FaceKeys.Step("Mandíbula à direita", "JawRight + JawOpen:.2"), FaceKeys.Step("Mandíbula à esquerda", "JawLeft + JawOpen:.2"),
            FaceKeys.Step("Mandíbula à frente", "JawForward"), FaceKeys.Step("Mandíbula para trás", "JawBackward"), FaceKeys.Step("Dentes cerrados", "JawClench"), FaceKeys.Step("Mandíbula erguida", "JawMandibleRaise"),
            FaceKeys.Step("Lábios fechados", "MouthClosed + JawOpen"), FaceKeys.Step("Lábio de cima para dentro", "LipSuckUpper"), FaceKeys.Step("Lábio de baixo para dentro", "LipSuckLower"),
            FaceKeys.Step("Cantos para dentro", "LipSuckCorner"), FaceKeys.Step("Boca em funil", "LipFunnel"), FaceKeys.Step("Bico", "LipPucker"),
            FaceKeys.Step("Lábio de cima levantado", "MouthUpperUp"), FaceKeys.Step("Lábio de cima fundo", "MouthUpperDeepen"), FaceKeys.Step("Lábio de baixo descido", "MouthLowerDown"),
            FaceKeys.Step("Boca para a direita", "MouthUpperRight MouthLowerRight"), FaceKeys.Step("Boca para a esquerda", "MouthUpperLeft MouthLowerLeft"),
            FaceKeys.Step("Cantos para cima", "MouthCornerPull + MouthCornerSlant"), FaceKeys.Step("Cantos para baixo", "MouthFrown"), FaceKeys.Step("Boca esticada", "MouthStretch"),
            FaceKeys.Step("Covinhas", "MouthDimple"), FaceKeys.Step("Lábio de cima empurrado", "MouthRaiserUpper"), FaceKeys.Step("Lábio de baixo empurrado", "MouthRaiserLower"),
            FaceKeys.Step("Lábios pressionados", "MouthPress"), FaceKeys.Step("Lábios apertados", "MouthTightener"),
            FaceKeys.Step("Língua para fora", "TongueOut + JawOpen:.45"), FaceKeys.Step("Língua para cima", "TongueUp + TongueOut JawOpen:.5"), FaceKeys.Step("Língua para baixo", "TongueDown + TongueOut JawOpen:.5"),
            FaceKeys.Step("Língua à direita", "TongueRight + TongueOut JawOpen:.5"), FaceKeys.Step("Língua à esquerda", "TongueLeft + TongueOut JawOpen:.5"), FaceKeys.Step("Língua enrolada", "TongueRoll + TongueOut JawOpen:.5"),
            FaceKeys.Step("Língua curvada para baixo", "TongueBendDown + TongueOut JawOpen:.5"), FaceKeys.Step("Língua curvada para cima", "TongueCurlUp + TongueOut JawOpen:.5"),
            FaceKeys.Step("Língua fina", "TongueSquish + TongueOut JawOpen:.5"), FaceKeys.Step("Língua larga", "TongueFlat + TongueOut JawOpen:.5"),
            FaceKeys.Step("Língua torcida à direita", "TongueTwistRight + TongueOut JawOpen:.5"), FaceKeys.Step("Língua torcida à esquerda", "TongueTwistLeft + TongueOut JawOpen:.5"),
            FaceKeys.Step("Garganta", "SoftPalateClose + JawOpen:.8"), FaceKeys.Step("Engolir", "ThroatSwallow"), FaceKeys.Step("Pescoço", "NeckFlex")
        };

        /// <summary>Expressões inteiras, prontas para clicar.</summary>
        public static readonly FaceStep[] Cards = Array.ConvertAll(new[] {
            FaceKeys.Step("Sorriso", "MouthCornerPull + MouthCornerSlant:.6 CheekSquint:.5 EyeSquint:.25", 1f),
            FaceKeys.Step("Risada", "MouthCornerPull JawOpen:.55 + CheekSquint:.8 MouthUpperUp:.3 EyeClosed:.9 BrowOuterUp:.4 BrowInnerUp:.4", 1f),
            FaceKeys.Step("Surpresa", "EyeWide JawOpen:.55 + BrowInnerUp BrowOuterUp LipFunnel:.3", 1f),
            FaceKeys.Step("Bravo", "BrowLowerer + BrowPinch NoseSneer:.6 EyeSquint:.4 MouthFrown:.7 MouthPress:.3", 1f),
            FaceKeys.Step("Triste", "MouthFrown + BrowInnerUp BrowOuterUp:.3 EyeClosed:.35 MouthRaiserLower:.4 EyeLookDown:.4", 1f),
            FaceKeys.Step("Nojo", "NoseSneer + BrowLowerer:.5 MouthUpperUp:.7 EyeSquint:.6 MouthFrown:.4 MouthLowerDown:.3", 1f),
            FaceKeys.Step("Medo", "EyeWide + BrowInnerUp BrowOuterUp:.4 MouthStretch JawOpen:.18 MouthFrown:.4", 1f),
            FaceKeys.Step("Piscar", "EyeClosed", 0.35f),
            FaceKeys.Step("Piscadela", "EyeClosedLeft + MouthCornerPullLeft MouthCornerPullRight:.5 CheekSquintLeft BrowOuterUpRight:.6", 0.8f),
            FaceKeys.Step("Língua", "TongueOut + JawOpen:.45 MouthCornerPull:.35", 1f),
            FaceKeys.Step("Travessura", "TongueOut EyeClosedRight + JawOpen:.4 MouthCornerPull:.9 BrowOuterUpLeft:.6", 1f),
            FaceKeys.Step("Bochechas", "CheekPuff + BrowLowerer:.3 EyeSquint:.2", 1f),
            FaceKeys.Step("Beijo", "LipPucker + EyeClosed CheekSquint:.3 BrowOuterUp:.3 BrowInnerUp:.3", 1f),
            FaceKeys.Step("Cantar", "LipFunnel + JawOpen:.5 EyeClosed:.8 BrowInnerUp:.6 BrowOuterUp:.5", 1f),
            FaceKeys.Step("Bocejo", "JawOpen + EyeClosed:.9 BrowInnerUp:.5 NoseSneer:.2 MouthStretch:.3", 1f),
            FaceKeys.Step("Sono", "EyeClosed:.6 + JawOpen:.08 EyeLookDown:.4 MouthFrown:.15", 1f),
            FaceKeys.Step("Emburrado", "MouthRaiserLower + MouthFrown:.7 BrowLowerer:.8 BrowPinch:.8 LipPucker:.25 EyeLookLeft:.5", 1f),
            FaceKeys.Step("Desconfiado", "EyeSquint:.45 + EyeLookRight:.8 BrowLowererLeft:.8 BrowOuterUpRight:.7 MouthUpperRight:.5 MouthLowerRight:.5 MouthPress:.4", 1f)
        }, s => { s.IsCard = true; return s; });
    }
}
