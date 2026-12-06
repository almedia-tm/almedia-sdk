using UnityEditor;
using UnityEngine;

namespace AlmediaSDK.Editor
{
    /// <summary>Inspector for AlmediaLinkSDK/UI/Pill materials.</summary>
    public class PillShaderGUI : ShaderGUI
    {
        private const string Help =
            "Assign this material to an Image that has the PillImage component; without it the pill draws " +
            "magenta. Distances are in RectTransform units. Shadow Y is positive downward. " +
            "A stroke fade runs along a CSS linear gradient of the rect: the angle is in CSS degrees " +
            "(0 points up, 90 right), and the colour is full at the first position and gone at the second " +
            "(0 to 1 along the gradient line). Equal positions turn the fade off. Stroke 2 draws under stroke 1. " +
            "The tail is a triangle on the right edge, or on the left one when PillImage has Tail On Left set. " +
            "It needs a base width and a length above 0; keep the base within the straight part of the edge.";

        public override void OnGUI(MaterialEditor materialEditor, MaterialProperty[] properties)
        {
            EditorGUILayout.HelpBox(Help, MessageType.Info);
            base.OnGUI(materialEditor, properties);
        }
    }
}
