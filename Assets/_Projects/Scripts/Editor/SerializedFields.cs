using System;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

namespace HeadBall.Editor
{
    /// <summary>Assigns private serialized fields by name and fails loudly when a field does not exist.</summary>
    internal static class SerializedFields
    {
        public static T Set<T>(this T target, string field, object value) where T : Object
        {
            using (var serialized = new SerializedObject(target))
            {
                SerializedProperty property = serialized.FindProperty(field);
                if (property == null) throw new ArgumentException($"{target.GetType().Name} has no serialized field '{field}'.");
                Assign(property, value);
                serialized.ApplyModifiedPropertiesWithoutUndo();
            }

            return target;
        }

        public static void Assign(SerializedProperty property, object value)
        {
            switch (value)
            {
                case null: property.objectReferenceValue = null; break;
                case Object reference: property.objectReferenceValue = reference; break;
                case bool boolean: property.boolValue = boolean; break;
                case int integer: property.intValue = integer; break;
                case float number: property.floatValue = number; break;
                case string text: property.stringValue = text; break;
                case Color color: property.colorValue = color; break;
                case Vector2 vector: property.vector2Value = vector; break;
                case Enum enumeration: property.intValue = Convert.ToInt32(enumeration); break;
                default: throw new ArgumentException($"Unsupported value type {value.GetType().Name} for '{property.propertyPath}'.");
            }
        }
    }
}
