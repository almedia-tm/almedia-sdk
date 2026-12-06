using TMPro;
using UnityEngine;

namespace AlmediaSDK.UI
{
    /// <summary>A rounded pill with a value, used for the reward amounts in a Link button message.</summary>
    [DisallowMultipleComponent]
    public class RewardPillView : MonoBehaviour
    {
        [SerializeField] private TMP_Text _value;

        public void Show(string value)
        {
            if (_value != null) _value.text = value ?? "";
            gameObject.SetActive(true);
        }

        internal bool CanShow(string value) => GlyphCoverage.Covers(_value, value);
    }
}
