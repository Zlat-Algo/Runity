using System;
using System.Collections.Generic;
using UnityEngine;

/// <summary>Русские названия частей Humanoid. Имена Transform и привязки анимаций остаются исходными.</summary>
public static class ГуманоидныеКости
{
    /// <summary>Имя кривой Animator для индекса HumanTrait, включая пальцы.</summary>
    public static string ИмяКривойМышцы(int индекс)
    {
        string имя = HumanTrait.MuscleName[индекс];
        string[] части = имя.Split(' ');
        if (индекс >= 55 && (части.Length == 3 || части.Length == 4) &&
            (части[0] == "Left" || части[0] == "Right"))
            return части[0] + "Hand." + части[1] + "." + string.Join(" ", части, 2, части.Length - 2);
        return имя;
    }
    static readonly HumanBodyBones[] все = СоздатьСписок();
    public static IReadOnlyList<HumanBodyBones> Все => все;

    static HumanBodyBones[] СоздатьСписок()
    {
        var список = new List<HumanBodyBones>();
        foreach (HumanBodyBones кость in Enum.GetValues(typeof(HumanBodyBones)))
            if (кость != HumanBodyBones.LastBone) список.Add(кость);
        return список.ToArray();
    }

    public static string Название(HumanBodyBones кость)
    {
        string имя = кость.ToString();
        bool левая = имя.StartsWith("Left", StringComparison.Ordinal);
        bool правая = имя.StartsWith("Right", StringComparison.Ordinal);
        if (левая || правая) имя = имя.Substring(левая ? 4 : 5);
        string сторона = левая ? "левая" : "правая";
        string средний = левая ? "левое" : "правое";
        string мужской = левая ? "левый" : "правый";
        string части = левая ? "левой" : "правой";
        if (левая || правая)
        {
            string название = имя switch
            {
                "Shoulder" => "Ключица (" + сторона + ")",
                "UpperArm" => "Плечо (" + средний + ")",
                "LowerArm" => "Предплечье (" + средний + ")",
                "Hand" => "Кисть (" + сторона + ")",
                "UpperLeg" => "Бедро (" + средний + ")",
                "LowerLeg" => "Голень (" + сторона + ")",
                "Foot" => "Стопа (" + сторона + ")",
                "Toes" => "Пальцы " + части + " стопы",
                "Eye" => "Глаз (" + мужской + ")",
                _ => null
            };
            if (название != null) return название;
            string[] пальцы = { "Thumb", "Index", "Middle", "Ring", "Little" };
            string[] русские = { "Большой", "Указательный", "Средний", "Безымянный", "Мизинец" };
            for (int i = 0; i < пальцы.Length; i++)
            {
                if (!имя.StartsWith(пальцы[i], StringComparison.Ordinal)) continue;
                string сустав = имя.Substring(пальцы[i].Length) switch
                {
                    "Proximal" => "ближняя фаланга",
                    "Intermediate" => "средняя фаланга",
                    "Distal" => "дальняя фаланга",
                    _ => null
                };
                return русские[i] + ", " + (сустав ?? "сустав") + " " + части + " кисти";
            }
        }
        return имя switch
        {
            "Hips" => "Таз", "Spine" => "Позвоночник", "Chest" => "Грудь",
            "UpperChest" => "Верх груди", "Neck" => "Шея", "Head" => "Голова",
            "Jaw" => "Нижняя челюсть", _ => "Неизвестная часть"
        };
    }

    /// <summary>Возвращает кость из существующего аватара. Для отсутствующей или недоступной кости возвращает null.</summary>
    public static Transform Найти(Animator аниматор, HumanBodyBones часть)
    {
        if (аниматор == null || аниматор.avatar == null || !аниматор.avatar.isValid || !аниматор.avatar.isHuman ||
            (int)часть < 0 || часть >= HumanBodyBones.LastBone) return null;
        try { return аниматор.GetBoneTransform(часть); }
        catch (InvalidOperationException) { return null; }
    }

    /// <summary>Русский псевдоним кости или null для несопоставленного объекта.</summary>
    public static string Псевдоним(Animator аниматор, Transform кость)
    {
        if (кость == null) return null;
        foreach (HumanBodyBones часть in все)
            if (Найти(аниматор, часть) == кость) return Название(часть);
        return null;
    }
}
