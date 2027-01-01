using TMPro;
using UnityEngine;

namespace TrainIdle.Game.UI
{
    /// <summary>
    /// The pencil beside the line's name in the Fleet manager and the field it opens over the name. Enter or a click
    /// anywhere else keeps what was typed, Esc leaves the name as it was. Both are normal objects in PF_Panel_Fleet
    /// (Body/LeftColumn/Header).
    /// </summary>
    public sealed class LineNameField : MonoBehaviour
    {
        [SerializeField] private UiButton renameButton;
        [Tooltip("Lies over the name while the player types. Off in the prefab.")]
        [SerializeField] private TMP_InputField field;

        private static LineNameField typing;
        private static int lastTypingFrame = -1;

        private int trainId;
        private bool opening;
        private bool wired;

        public UiButton RenameButton => renameButton;
        public TMP_InputField Field => field;

        /// <summary>The player types a name, or did so this frame: keys belong to the name (also the Esc or Enter that ends it).</summary>
        public static bool IsTyping => (typing != null && typing.isActiveAndEnabled) || lastTypingFrame == Time.frameCount;

        public void Configure(UiButton button, TMP_InputField input)
        {
            renameButton = button; field = input;
        }

        /// <summary>The line the pencil is for.</summary>
        public void Show(TrainState train)
        {
            if (renameButton == null || field == null || train == null) return;
            int id = train.id;
            renameButton.Set("Rename", () => Begin(id), true, UiButtonStyle.View);
        }

        public void Begin(int id)
        {
            TrainState train = GameContext.Current?.Fleet?.GetTrain(id);
            if (train == null || field == null) return;
            if (!wired)
            {
                wired = true;
                field.characterLimit = FleetManager.LineNameLength;
                field.onValidateInput = Allow;
                field.onEndEdit.AddListener(Finish);
            }
            trainId = id;
            opening = true;
            typing = this;
            field.gameObject.SetActive(true);
            field.SetTextWithoutNotify(train.name);
            field.ActivateInputField(); // all of it is selected: typing replaces it
        }

        /// <summary>Only what the game's font can show, and nothing that texts would read as a tag.</summary>
        private char Allow(string text, int at, char c) =>
            FleetManager.IsLineNameLetter(c) && (field.textComponent.font == null || field.textComponent.font.HasCharacter(c)) ? c : '\0';

        private void Finish(string text)
        {
            if (typing != this) return;
            typing = null;
            opening = false;
            lastTypingFrame = Time.frameCount;
            if (!field.wasCanceled) GameContext.Current?.Fleet?.RenameLine(trainId, text);
        }

        // The field can't be switched off from its own event (the event system is still busy with it).
        private void LateUpdate()
        {
            if (field == null || !field.gameObject.activeSelf) return;
            if (field.isFocused) opening = false;
            else if (!opening)
            {
                typing = typing == this ? null : typing;
                field.gameObject.SetActive(false);
            }
        }

        private void OnDisable()
        {
            opening = false;
            if (typing == this) typing = null;
        }
    }
}
