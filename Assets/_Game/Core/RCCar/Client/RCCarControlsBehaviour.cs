using ARParty.RCCar.Sim;
using UnityEngine;
using UnityEngine.UIElements;

namespace ARParty.RCCar.Client
{
    /// <summary>
    /// Thin MonoBehaviour host for RCCarControls.uxml. The platform shell embeds the same
    /// RCCarControlsView directly inside its own UI Toolkit document; a sandbox scene can
    /// instead attach this component next to a UIDocument pointing at RCCarControls.uxml.
    /// </summary>
    [RequireComponent(typeof(UIDocument))]
    public sealed class RCCarControlsBehaviour : MonoBehaviour, IDriveInput
    {
        private UIDocument document;
        private RCCarControlsView view;

        public RCCarControlsView View => view;

        private void Awake()
        {
            document = GetComponent<UIDocument>();
        }

        private void OnEnable()
        {
            if (document == null) document = GetComponent<UIDocument>();
            VisualElement root = document != null ? document.rootVisualElement : null;
            if (root == null) return;

            view = new RCCarControlsView(root);
            view.SetVisible(true);
        }

        private void Update()
        {
            view?.Poll();
        }

        private void OnDisable()
        {
            if (view != null)
            {
                view.Dispose();
                view = null;
            }
        }

        private void OnApplicationFocus(bool hasFocus)
        {
            view?.OnApplicationFocus(hasFocus);
        }

        private void OnApplicationPause(bool isPaused)
        {
            view?.OnApplicationPause(isPaused);
        }

        public DriveCommand Sample(uint tick)
        {
            return view != null ? view.Sample(tick) : DriveCommand.Neutral(tick);
        }
    }
}
