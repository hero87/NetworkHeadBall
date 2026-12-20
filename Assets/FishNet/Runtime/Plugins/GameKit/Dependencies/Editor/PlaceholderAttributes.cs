using UnityEngine;

namespace Sirenix.OdinInspector
{
#if !ODIN_INSPECTOR

    public class TabGroupAttribute : PropertyAttribute
    {
        public bool foldEverything;
        public string name;

        public TabGroupAttribute(string name, bool foldEverything = false)
        {
            this.foldEverything = foldEverything;
            this.name = name;
        }
    }

    public class ShowIfAttribute : PropertyAttribute
    {
        public ShowIfAttribute(string comparedPropertyName, object comparedValue,
            DisablingType disablingType = DisablingType.DontDraw)
        {
            this.comparedPropertyName = comparedPropertyName;
            this.comparedValue = comparedValue;
            this.disablingType = disablingType;
        }

        #region Fields

        public string comparedPropertyName { get; private set; }
        public object comparedValue { get; private set; }
        public DisablingType disablingType { get; private set; }

        public enum DisablingType
        {
            ReadOnly = 2,
            DontDraw = 3
        }

        #endregion
    }

#endif
}