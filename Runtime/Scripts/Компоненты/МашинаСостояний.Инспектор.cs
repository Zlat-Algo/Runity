#if UNITY_EDITOR
using System;
using UnityEditor;
using UnityEngine;

[CustomEditor(typeof(МашинаСостояний)), CanEditMultipleObjects]
internal sealed class МашинаСостоянийEditor : RunityEditor<МашинаСостояний>
{
    string _сигнал = "";
    int _раскрытьСостояние = -1, _раскрытьПереход = -1;

    SerializedProperty Состояния => serializedObject.FindProperty("_состояния");
    SerializedProperty Переходы => serializedObject.FindProperty("_переходы");
    SerializedProperty Начальное => serializedObject.FindProperty("_начальное");
    static string Строка(SerializedProperty p, string имя) => p.FindPropertyRelative(имя).stringValue;

    protected override void Отрисовать()
    {
        Отметить("состояния", "переходы", "начальное");
        if (serializedObject.isEditingMultipleObjects)
        {
            EditorGUILayout.HelpBox("Настраивайте машину состояний по одному объекту.", MessageType.Info);
            return;
        }

        serializedObject.Update();
        if (Application.isPlaying) ПоказатьТекущее();
        using (new EditorGUI.DisabledScope(Application.isPlaying))
        {
            ВыбратьСостояние(Начальное, "Начальное состояние");
            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Состояния", EditorStyles.boldLabel);
            SerializedProperty состояния = Состояния;
            for (int i = 0; i < состояния.arraySize; i++)
            {
                SerializedProperty состояние = состояния.GetArrayElementAtIndex(i);
                string имя = Строка(состояние, "имя");
                if (i == _раскрытьСостояние) { состояние.isExpanded = true; _раскрытьСостояние = -1; }
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.BeginHorizontal();
                состояние.isExpanded = EditorGUILayout.Foldout(состояние.isExpanded,
                    (Строка(состояние, "_идентификатор") == Начальное.stringValue ? "Начальное · " : "") +
                    (string.IsNullOrWhiteSpace(имя) ? "Без имени" : имя), true);
                bool удалить = GUILayout.Button("−", GUILayout.Width(24));
                EditorGUILayout.EndHorizontal();
                if (удалить)
                {
                    EditorGUILayout.EndVertical();
                    УдалитьСостояние(i);
                    ЗавершитьИзменение();
                    return;
                }
                if (состояние.isExpanded)
                {
                    EditorGUILayout.PropertyField(состояние.FindPropertyRelative("имя"), new GUIContent("Имя"));
                    EditorGUILayout.PropertyField(состояние.FindPropertyRelative("приВходе"), new GUIContent("При входе"), true);
                    EditorGUILayout.PropertyField(состояние.FindPropertyRelative("приВыходе"), new GUIContent("При выходе"), true);
                }
                EditorGUILayout.EndVertical();
            }
            if (GUILayout.Button("Добавить состояние")) { ДобавитьСостояние(); return; }

            EditorGUILayout.Space();
            EditorGUILayout.LabelField("Переходы", EditorStyles.boldLabel);
            SerializedProperty переходы = Переходы;
            for (int i = 0; i < переходы.arraySize; i++)
            {
                SerializedProperty переход = переходы.GetArrayElementAtIndex(i);
                if (i == _раскрытьПереход) { переход.isExpanded = true; _раскрытьПереход = -1; }
                string заголовок = ИмяПоНомеру(Строка(переход, "от")) + " → " + ИмяПоНомеру(Строка(переход, "куда"));
                EditorGUILayout.BeginVertical(EditorStyles.helpBox);
                EditorGUILayout.BeginHorizontal();
                переход.isExpanded = EditorGUILayout.Foldout(переход.isExpanded, заголовок, true);
                bool удалить = GUILayout.Button("−", GUILayout.Width(24));
                EditorGUILayout.EndHorizontal();
                if (удалить)
                {
                    EditorGUILayout.EndVertical();
                    переходы.DeleteArrayElementAtIndex(i);
                    ЗавершитьИзменение();
                    return;
                }
                if (переход.isExpanded) НарисоватьПереход(переход);
                EditorGUILayout.EndVertical();
            }
            using (new EditorGUI.DisabledScope(Состояния.arraySize < 2))
                if (GUILayout.Button("Добавить переход")) { ДобавитьПереход(); return; }
            if (Состояния.arraySize < 2)
                EditorGUILayout.HelpBox("Для перехода добавьте два состояния.", MessageType.Info);
        }
        serializedObject.ApplyModifiedProperties();
        string ошибка = компонент.ОшибкаКонфигурации();
        if (ошибка != null) EditorGUILayout.HelpBox(ошибка, MessageType.Warning);
    }

    void НарисоватьПереход(SerializedProperty p)
    {
        ВыбратьСостояние(p.FindPropertyRelative("от"), "Из состояния");
        ВыбратьСостояние(p.FindPropertyRelative("куда"), "В состояние");
        SerializedProperty авто = p.FindPropertyRelative("автоматически");
        EditorGUI.BeginChangeCheck();
        bool новыйАвто = EditorGUILayout.Popup("Срабатывает", авто.boolValue ? 1 : 0,
            new[] { "По сигналу", "По условию" }) == 1;
        if (EditorGUI.EndChangeCheck())
        {
            авто.boolValue = новыйАвто;
            if (новыйАвто) p.FindPropertyRelative("проверятьУсловие").boolValue = true;
        }
        if (авто.boolValue)
        {
            EditorGUILayout.HelpBox("Условие проверяется каждый кадр. Автопереход не получает участника сигнала.", MessageType.None);
        }
        else
        {
            EditorGUILayout.PropertyField(p.FindPropertyRelative("сигнал"), new GUIContent("Имя сигнала"));
            EditorGUILayout.PropertyField(p.FindPropertyRelative("проверятьУсловие"), new GUIContent("Проверять условие"));
        }
        if (p.FindPropertyRelative("проверятьУсловие").boolValue)
            EditorGUILayout.PropertyField(p.FindPropertyRelative("условие"), new GUIContent("Условие"), true);
        EditorGUILayout.PropertyField(p.FindPropertyRelative("приоритет"), new GUIContent("Приоритет",
            "Выбирается подходящий переход с наибольшим приоритетом. При равенстве переход отменяется."));
    }

    string ИмяПоНомеру(string id)
    {
        SerializedProperty состояния = Состояния;
        for (int i = 0; i < состояния.arraySize; i++)
        {
            SerializedProperty p = состояния.GetArrayElementAtIndex(i);
            if (Строка(p, "_идентификатор") == id) return Строка(p, "имя");
        }
        return "Не выбрано";
    }

    void ВыбратьСостояние(SerializedProperty поле, string подпись)
    {
        SerializedProperty состояния = Состояния;
        string[] имена = new string[состояния.arraySize + 1];
        string[] номера = new string[имена.Length];
        имена[0] = "Не выбрано";
        int выбранное = 0;
        for (int i = 0; i < состояния.arraySize; i++)
        {
            SerializedProperty p = состояния.GetArrayElementAtIndex(i);
            номера[i + 1] = Строка(p, "_идентификатор");
            имена[i + 1] = string.IsNullOrWhiteSpace(Строка(p, "имя")) ? "Без имени" : Строка(p, "имя");
            if (!string.IsNullOrEmpty(номера[i + 1]) && номера[i + 1] == поле.stringValue) выбранное = i + 1;
        }
        EditorGUI.BeginChangeCheck();
        int новое = EditorGUILayout.Popup(подпись, выбранное, имена);
        if (EditorGUI.EndChangeCheck()) поле.stringValue = номера[новое] ?? "";
    }

    void ПоказатьТекущее()
    {
        МашинаСостояний машина = компонент;
        EditorGUILayout.LabelField("Во время игры", EditorStyles.boldLabel);
        EditorGUILayout.LabelField("Текущее состояние", машина.запущена ? машина.текущееСостояние : "Не запущена");
        if (!машина.запущена)
        {
            if (GUILayout.Button("Запустить")) машина.Запустить();
        }
        else
        {
            СостояниеМашины[] состояния = машина.Состояния;
            string[] имена = Array.ConvertAll(состояния, с => с?.имя ?? "Без имени");
            int индекс = Array.IndexOf(имена, машина.текущееСостояние);
            EditorGUI.BeginChangeCheck();
            int новое = EditorGUILayout.Popup("Переключить", индекс, имена);
            if (EditorGUI.EndChangeCheck() && новое >= 0 && новое < имена.Length) машина.СменитьСостояние(имена[новое]);
            _сигнал = EditorGUILayout.TextField("Сигнал", _сигнал);
            using (new EditorGUI.DisabledScope(string.IsNullOrWhiteSpace(_сигнал)))
                if (GUILayout.Button("Послать сигнал")) машина.ПослатьСигнал(_сигнал);
            if (машина.автопроверкаЗаблокирована && GUILayout.Button("Возобновить проверку"))
                машина.ВозобновитьПроверку();
        }
        if (!string.IsNullOrEmpty(машина.последняяОшибка))
            EditorGUILayout.HelpBox(машина.последняяОшибка, MessageType.Warning);
        EditorGUILayout.Space();
    }

    void ДобавитьСостояние()
    {
        serializedObject.ApplyModifiedProperties();
        МашинаСостояний машина = компонент;
        int номер = 1;
        while (машина.НайтиСостояние("Состояние " + номер) != null) номер++;
        Undo.RecordObject(машина, "Добавить состояние");
        if (машина.ДобавитьСостояние("Состояние " + номер))
        {
            _раскрытьСостояние = машина.Состояния.Length - 1;
            ЗаписатьИзменение(машина);
        }
        GUIUtility.ExitGUI();
    }

    void ДобавитьПереход()
    {
        serializedObject.ApplyModifiedProperties();
        МашинаСостояний машина = компонент;
        СостояниеМашины[] состояния = машина.Состояния;
        if (состояния.Length < 2) return;
        int номер = Переходы.arraySize + 1;
        Undo.RecordObject(машина, "Добавить переход");
        if (машина.ДобавитьПереход(состояния[0]?.имя, состояния[1]?.имя, "Сигнал " + номер))
        {
            _раскрытьПереход = номер - 1;
            ЗаписатьИзменение(машина);
        }
        GUIUtility.ExitGUI();
    }

    void УдалитьСостояние(int индекс)
    {
        SerializedProperty состояния = Состояния, переходы = Переходы;
        string id = Строка(состояния.GetArrayElementAtIndex(индекс), "_идентификатор");
        int число = 0;
        for (int i = 0; i < переходы.arraySize; i++)
        {
            SerializedProperty p = переходы.GetArrayElementAtIndex(i);
            if (Строка(p, "от") == id || Строка(p, "куда") == id) число++;
        }
        if (число > 0 && !EditorUtility.DisplayDialog("Удалить состояние?",
            "Также будут удалены связанные переходы (" + число + ").", "Удалить", "Отмена")) return;
        for (int i = переходы.arraySize - 1; i >= 0; i--)
        {
            SerializedProperty p = переходы.GetArrayElementAtIndex(i);
            if (Строка(p, "от") == id || Строка(p, "куда") == id) переходы.DeleteArrayElementAtIndex(i);
        }
        состояния.DeleteArrayElementAtIndex(индекс);
        if (Начальное.stringValue == id) Начальное.stringValue = "";
    }

    void ЗавершитьИзменение()
    {
        serializedObject.ApplyModifiedProperties();
        GUIUtility.ExitGUI();
    }

    static void ЗаписатьИзменение(МашинаСостояний машина)
    {
        EditorUtility.SetDirty(машина);
        PrefabUtility.RecordPrefabInstancePropertyModifications(машина);
    }

    public override bool RequiresConstantRepaint() => Application.isPlaying;
}
#endif
