using BepInEx;

namespace AutoSeekToggle
{
    [BepInPlugin("com.lorddust.autoseektoggle", "AutoSeek Toggle Diagnostic", "1.0.3")]
    public sealed class Plugin : BaseUnityPlugin
    {
        private bool updateLogged;

        private void Awake()
        {
            Logger.LogInfo("[AST-DIAG-1.0.3] Awake reached.");
            Logger.LogInfo("[AST-DIAG-1.0.3] Plugin type: " + GetType().FullName);
            Logger.LogInfo("[AST-DIAG-1.0.3] Assembly: " + GetType().Assembly.FullName);
        }

        private void OnEnable()
        {
            Logger.LogInfo("[AST-DIAG-1.0.3] OnEnable reached.");
        }

        private void Start()
        {
            Logger.LogInfo("[AST-DIAG-1.0.3] Start reached.");
        }

        private void Update()
        {
            if (updateLogged)
                return;

            updateLogged = true;
            Logger.LogInfo("[AST-DIAG-1.0.3] First Update reached.");
        }

        private void OnDestroy()
        {
            Logger.LogInfo("[AST-DIAG-1.0.3] OnDestroy reached.");
        }
    }
}
