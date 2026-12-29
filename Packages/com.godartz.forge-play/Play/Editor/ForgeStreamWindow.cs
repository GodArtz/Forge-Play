using UnityEditor;
using UnityEngine;

namespace GodArtz.Forge.Play {
    /// <summary>
    /// Saída de vídeo local da câmera de fotos: só a imagem, sem controles, para o OBS ou outro programa capturar a janela.
    /// Nada sai do computador por aqui.
    /// </summary>
    internal sealed class ForgeStreamWindow : EditorWindow {
        public static void Open() {
            var isNew = !HasOpenInstances<ForgeStreamWindow>();
            var w = GetWindow<ForgeStreamWindow>(true, "Forge Transmissão");
            w.minSize = new Vector2(320, 180);
            if (isNew) w.position = new Rect(120, 120, 960, 540);
            w.Show();
            // O jogo continua com o teclado e o mouse.
            var game = System.Type.GetType("UnityEditor.GameView,UnityEditor");
            if (game != null) FocusWindowIfItsOpen(game);
        }

        private void OnEnable() => EditorApplication.update += Repaint;
        private void OnDisable() => EditorApplication.update -= Repaint;

        private void OnGUI() {
            // No Play o Unity escurece as janelas do editor; aqui a cor tem que sair exata.
            GUI.color = Color.white;
            var all = new Rect(0, 0, position.width, position.height);
            EditorGUI.DrawRect(all, Color.black);
            var image = PhotoCamera.Stream;
            if (image != null) {
                if (Event.current.type == EventType.Repaint) GUI.DrawTexture(all, image, ScaleMode.ScaleToFit, false);
                return;
            }
            GUI.Label(all, Tx.T("A imagem aparece aqui com a câmera aberta em\nModo de Câmera > Transmissão local."), new GUIStyle(EditorStyles.centeredGreyMiniLabel) { fontSize = 12 });
        }
    }
}
