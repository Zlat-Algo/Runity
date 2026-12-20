using System;
using System.Collections;
using System.IO;
using UnityEngine;
using UnityEngine.UI;

// Проверка выбранного свойства после удаления неиспользуемого кода IL2CPP.
public sealed class Stage023PlayerProbe : MonoBehaviour
{
    public ОтображениеЗначения вывод;
    public ОтображениеЗначения второйВывод;
    public Stage023Fixture источник;

    IEnumerator Start()
    {
        yield return null;
        yield return null;
        string[] args = Environment.GetCommandLineArgs();
        int i = Array.IndexOf(args, "-runityStage023Result");
        if (i < 0 || i + 1 >= args.Length) yield break;
        bool ok = вывод != null && источник != null && вывод.значение is float f && Mathf.Abs(f - 42) < .001f
            && вывод.текст is Text text && text.text == "42 / 17"
            && второйВывод != null && второйВывод.текст is Text custom && custom.text == "Готово";
        File.WriteAllText(args[i + 1], ok ? "RUNITY_STAGE023_PLAYER_PASS" : "RUNITY_STAGE023_PLAYER_FAIL");
        Application.Quit(ok ? 0 : 1);
    }
}
