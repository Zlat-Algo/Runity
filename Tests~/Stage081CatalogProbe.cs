#if UNITY_EDITOR
using System;
using System.Collections.Generic;
using UnityEngine;

public class Stage081CatalogBase : MonoBehaviour
{
    public int НаследуемаяНастройка { get; set; }
}

public class Stage081CatalogProbe : Stage081CatalogBase
{
    public static int GetterCalls;
    public int ОпасноеЧтение { get { GetterCalls++; throw new Exception("Getter executed"); } }
    public int Поле;
    public new int НаследуемаяНастройка;
    public LayerMask Маска;
    [ТекущееСостояние] public int Состояние { get; set; }
    public int ВызванноеЧисло;
    public string ВызванныйТекст;
    public void Сделать(int число) { ВызванноеЧисло = число; }
    public void Сделать(string текст) { ВызванныйТекст = текст; }
    public РежимФизическогоТела Режим;
    public void УстановитьРежим(РежимФизическогоТела режим) { Режим = режим; }
    public Теги ИсточникТегов { get; set; }
    public Теги ПолученныеТеги;
    public List<Transform> ИсходныйСписок { get; set; } = new List<Transform>();
    public List<Transform> ЦелевойСписок { get; set; }
    public Transform[] ИсходныйМассив { get; set; } = Array.Empty<Transform>();
    public Transform[] ЦелевойМассив { get; set; }
    public void УстановитьМетки(Теги теги) { ПолученныеТеги = теги; }
    public void НеПоддерживается(ref int число) { }
}

#endif
