using System;
using System.Collections.Generic;
#if UNITY_EDITOR
using UnityEditor;
#endif
using UnityEngine;

/// <summary>
/// Что происходит после реплики или ответа
/// </summary>
public enum ПереходДиалога { Дальше, КРеплике, Закончить }

/// <summary>
/// Вариант ответа игрока
/// </summary>
[Serializable]
public class ОтветДиалога
{
    [Подсказка("Что написано на кнопке ответа")]
    public string текст = "Ответ";

    [Подсказка("Дальше - к следующей реплике по порядку, К реплике - к реплике с указанным номером, Закончить - завершить разговор")]
    public ПереходДиалога переход;

    [Подсказка("Номер реплики, к которой перейти. Реплики считаются с нуля")]
    public int номерРеплики;

    [Подсказка("Если написать сюда слово, то при выборе ответа сработает реакция с таким же словом у Собеседника или Окна диалога")]
    public string метка = "";

    [Подсказка("Ответ показывается, только если этот флажок диалогов включён. «!имя» - только если выключен. Пусто - всегда")]
    public string условие = "";

    [Подсказка("Какой флажок диалогов включить при выборе ответа, например «помогИгроку». «!имя» выключает флажок")]
    public string запомнить = "";
}

/// <summary>
/// Одна реплика разговора
/// </summary>
[Serializable]
public class РепликаДиалога
{
    [Подсказка("Кто говорит. Имя показывается над текстом")]
    public string говорящий = "";

    [Подсказка("Картинка говорящего. Можно не указывать")]
    public Sprite портрет;

    [Подсказка("Новый фон сцены (для визуальной новеллы). Показывается в картинке «Фон» Окна диалога и остаётся до следующей смены. Можно не указывать")]
    public Sprite фон;

    [МногострочныйТекст(3), Подсказка("Что говорит персонаж")]
    public string текст = "";

    [Подсказка("Варианты ответа. Если их нет, разговор идёт дальше по нажатию")]
    public List<ОтветДиалога> ответы = new List<ОтветДиалога>();

    [Подсказка("Что происходит после реплики, если у неё нет ответов")]
    public ПереходДиалога переход;

    [Подсказка("Номер реплики, к которой перейти. Реплики считаются с нуля")]
    public int номерРеплики;

    [Подсказка("Если написать сюда слово, то при показе реплики сработает реакция с таким же словом")]
    public string метка = "";

    [Подсказка("Реплика показывается, только если этот флажок диалогов включён. «!имя» - только если выключен. Пусто - всегда. Пропущенная реплика переходит дальше, как указано в ней")]
    public string условие = "";
}

/// <summary>
/// Разговор: реплики по порядку и варианты ответа, которые ведут к другим репликам.
/// Показывается в Окне диалога, а запускается Собеседником
/// </summary>
public class Диалог : ScriptableObject
{
    [SerializeField] List<РепликаДиалога> _реплики = new List<РепликаДиалога> { new РепликаДиалога { говорящий = "Персонаж", текст = "Привет!" } };
    /// <summary>
    /// Реплики разговора. Разговор начинается с реплики номер 0
    /// </summary>
    public List<РепликаДиалога> реплики => _реплики;

    /// <summary>
    /// Даёт реплику по номеру или пусто, если такой нет
    /// </summary>
    public РепликаДиалога Реплика(Число номер) => номер >= 0 && номер < _реплики.Count ? _реплики[номер] : null;

    // Флажки диалогов хранятся в сохранениях под своим префиксом, а их список - отдельно, чтобы их можно было сбросить для новой игры
    const string префиксФлажка = "Runity.Флажок.";
    const string ключСписка = "Runity.Флажки";

    /// <summary>
    /// Даёт "да", если условие выполнено: флажок диалогов с таким именем включён («!имя» - выключен). Пустое условие выполнено всегда
    /// </summary>
    public static Флажок УсловиеВыполнено(Строка условие)
    {
        string текст = ((string)условие ?? "").Trim();
        if (текст.Length == 0) return true;
        bool наоборот = текст.StartsWith("!");
        if (наоборот) текст = текст.Substring(1).Trim();
        return (PlayerPrefs.GetInt(префиксФлажка + текст, 0) == 1) != наоборот;
    }

    /// <summary>
    /// Включает флажок диалогов с таким именем («!имя» - выключает). Флажки помнятся между запусками игры, пока их не сбросят
    /// </summary>
    public static void Запомнить(Строка что)
    {
        string текст = ((string)что ?? "").Trim();
        if (текст.Length == 0) return;
        bool выключить = текст.StartsWith("!");
        if (выключить) текст = текст.Substring(1).Trim();
        if (текст.Length == 0) return;
        if (выключить) PlayerPrefs.DeleteKey(префиксФлажка + текст);
        else
        {
            PlayerPrefs.SetInt(префиксФлажка + текст, 1);
            List<string> список = ВключённыеФлажки();
            if (!список.Contains(текст)) { список.Add(текст); PlayerPrefs.SetString(ключСписка, string.Join("\n", список)); }
        }
        Сохранения.ЗаписатьПозже();
    }

    /// <summary>
    /// Выключает все флажки диалогов - например, для новой игры
    /// </summary>
    public static void СброситьФлажки()
    {
        foreach (string имя in ВключённыеФлажки()) PlayerPrefs.DeleteKey(префиксФлажка + имя);
        PlayerPrefs.DeleteKey(ключСписка);
        Сохранения.ЗаписатьПозже();
    }

    /// <summary>
    /// Имена включённых флажков диалогов
    /// </summary>
    public static List<string> ВключённыеФлажки()
    {
        List<string> список = new List<string>();
        foreach (string имя in PlayerPrefs.GetString(ключСписка, "").Split('\n'))
            if (имя.Length > 0 && PlayerPrefs.GetInt(префиксФлажка + имя, 0) == 1 && !список.Contains(имя)) список.Add(имя);
        return список;
    }

    /// <summary>
    /// Куда ведёт переход от реплики с этим номером. -1 означает конец разговора
    /// </summary>
    public Число Следующая(Число текущая, ПереходДиалога переход, Число номерРеплики)
    {
        switch (переход)
        {
            case ПереходДиалога.Закончить: return -1;
            case ПереходДиалога.КРеплике: return номерРеплики >= 0 && номерРеплики < _реплики.Count ? (int)номерРеплики : -1;
            default: return (int)текущая + 1 < _реплики.Count ? (int)текущая + 1 : -1;
        }
    }
}

#if UNITY_EDITOR
[CustomEditor(typeof(Диалог))]
internal class ДиалогEditor : Editor
{
    public override void OnInspectorGUI()
    {
        EditorGUILayout.HelpBox("Добавьте реплики. Номер реплики написан слева - на него могут ссылаться ответы. Если у реплики нет ответов, разговор идёт дальше по нажатию", MessageType.None);
        EditorGUILayout.Space();

        serializedObject.Update();
        SerializedProperty реплики = serializedObject.FindProperty("_реплики");
        for (int i = 0; i < реплики.arraySize; i++)
        {
            SerializedProperty реплика = реплики.GetArrayElementAtIndex(i);
            string говорящий = реплика.FindPropertyRelative("говорящий").stringValue;
            string текст = реплика.FindPropertyRelative("текст").stringValue;
            string кратко = текст.Length > 40 ? текст.Substring(0, 40) + "..." : текст;

            EditorGUILayout.BeginHorizontal();
            реплика.isExpanded = EditorGUILayout.Foldout(реплика.isExpanded, $"{i}. {говорящий}: {кратко}", true);
            using (new EditorGUI.DisabledScope(i == 0))
                if (GUILayout.Button(new GUIContent("▲", "Поднять реплику выше. Ответы, которые ведут к ней, поправятся сами"), EditorStyles.miniButtonLeft, GUILayout.Width(24)))
                {
                    Переставить(реплики, i, i - 1);
                    EditorGUILayout.EndHorizontal();
                    break;
                }
            using (new EditorGUI.DisabledScope(i == реплики.arraySize - 1))
                if (GUILayout.Button(new GUIContent("▼", "Опустить реплику ниже. Ответы, которые ведут к ней, поправятся сами"), EditorStyles.miniButtonMid, GUILayout.Width(24)))
                {
                    Переставить(реплики, i, i + 1);
                    EditorGUILayout.EndHorizontal();
                    break;
                }
            if (GUILayout.Button(new GUIContent("✕", "Удалить реплику"), EditorStyles.miniButtonRight, GUILayout.Width(24))
                && EditorUtility.DisplayDialog("Удалить реплику?", $"Удалить реплику {i} ({говорящий}: {кратко})? Ответы, которые вели к ней, будут заканчивать разговор", "Удалить", "Отмена"))
            {
                Удалить(реплики, i);
                EditorGUILayout.EndHorizontal();
                break;
            }
            EditorGUILayout.EndHorizontal();

            if (!реплика.isExpanded) continue;

            EditorGUI.indentLevel++;
            SerializedProperty поле = реплика.Copy();
            SerializedProperty конец = реплика.GetEndProperty();
            bool внутрь = true;
            while (поле.NextVisible(внутрь) && !SerializedProperty.EqualContents(поле, конец))
            {
                внутрь = false;
                if (поле.name == "номерРеплики" && реплика.FindPropertyRelative("переход").enumValueIndex != (int)ПереходДиалога.КРеплике) continue;
                if ((поле.name == "переход" || поле.name == "номерРеплики") && реплика.FindPropertyRelative("ответы").arraySize > 0) continue;
                EditorGUILayout.PropertyField(поле, true);
            }
            EditorGUI.indentLevel--;
            EditorGUILayout.Space(4);
        }

        if (GUILayout.Button("Добавить реплику"))
        {
            реплики.arraySize++;
            SerializedProperty новая = реплики.GetArrayElementAtIndex(реплики.arraySize - 1);
            новая.FindPropertyRelative("текст").stringValue = "";
            новая.FindPropertyRelative("ответы").arraySize = 0;
            новая.FindPropertyRelative("переход").enumValueIndex = 0;
            новая.FindPropertyRelative("метка").stringValue = "";
            новая.isExpanded = true;
        }
        serializedObject.ApplyModifiedProperties();

        EditorGUILayout.Space();
        Справка.ОтобразитьВИнспекторе(typeof(Диалог), new[] { "реплики" });
    }

    // Все переходы «К реплике» в диалоге: у самих реплик и у их ответов
    static System.Collections.Generic.IEnumerable<SerializedProperty> Переходы(SerializedProperty реплики)
    {
        for (int i = 0; i < реплики.arraySize; i++)
        {
            SerializedProperty реплика = реплики.GetArrayElementAtIndex(i);
            yield return реплика;
            SerializedProperty ответы = реплика.FindPropertyRelative("ответы");
            for (int j = 0; j < ответы.arraySize; j++) yield return ответы.GetArrayElementAtIndex(j);
        }
    }

    // Номера реплик сдвигаются, поэтому переходы на них исправляются: иначе ответы молча вели бы не туда
    static void Удалить(SerializedProperty реплики, int номер)
    {
        foreach (SerializedProperty переход in Переходы(реплики))
        {
            if (переход.FindPropertyRelative("переход").enumValueIndex != (int)ПереходДиалога.КРеплике) continue;
            SerializedProperty куда = переход.FindPropertyRelative("номерРеплики");
            if (куда.intValue == номер) переход.FindPropertyRelative("переход").enumValueIndex = (int)ПереходДиалога.Закончить;
            else if (куда.intValue > номер) куда.intValue--;
        }
        реплики.DeleteArrayElementAtIndex(номер);
    }

    static void Переставить(SerializedProperty реплики, int откуда, int куда)
    {
        foreach (SerializedProperty переход in Переходы(реплики))
        {
            if (переход.FindPropertyRelative("переход").enumValueIndex != (int)ПереходДиалога.КРеплике) continue;
            SerializedProperty номер = переход.FindPropertyRelative("номерРеплики");
            if (номер.intValue == откуда) номер.intValue = куда;
            else if (номер.intValue == куда) номер.intValue = откуда;
        }
        // «Дальше» у соседних реплик означает «к следующей по порядку», и после перестановки это честно другая реплика
        реплики.MoveArrayElement(откуда, куда);
    }
}
#endif
