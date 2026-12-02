using TMPro;
using UnityEngine;
using UnityEngine.UI;

public class ObjectDescriptionCard : MonoBehaviour
{
    [SerializeField] private TMP_Text playerLabel;
    [SerializeField] private TMP_Text objectName;
    [SerializeField] private TMP_Text description;
    [SerializeField] private TMP_Text status;

    public void Configure(int playerIndex, Color playerColor)
    {
        playerLabel.text = $"P{playerIndex + 1} VIEWING";
        playerLabel.color = playerColor;
        Clear();
    }

    public void Show(ObjectDefinition definition, string statusText)
    {
        objectName.text = definition.DisplayName;
        description.text = definition.Description;
        status.text = statusText;
    }

    public void Clear()
    {
        objectName.text = "INSPECT AN OBJECT";
        description.text = "Point at an object to see what it does.";
        status.text = "";
    }
}