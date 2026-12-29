#if UNITY_EDITOR
using System;
using System.Collections;
using System.IO;
using System.Text.RegularExpressions;
using UnityEditor;
using UnityEngine;
using Object = UnityEngine.Object;

// Run as a coroutine in Play Mode in the isolated validation project.
public static class Stage127Contact
{
    static void Check(bool condition, string message)
    {
        if (!condition) throw new Exception(message);
    }

    static IEnumerator Steps()
    {
        yield return new WaitForFixedUpdate();
        yield return new WaitForFixedUpdate();
        yield return new WaitForFixedUpdate();
    }

    public static void LegacyPrefab()
    {
        Check(!Application.isPlaying && Application.isBatchMode &&
            Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"),
            "Use Edit Mode in the isolated validation project.");
        string name = "Stage127Contact_" + Guid.NewGuid().ToString("N") + ".prefab";
        string asset = "Assets/" + name;
        var root = new GameObject("Contact migration");
        try
        {
            var touch = root.AddComponent<Касание>();
            Check(touch.режимКонтакта == Касание.РежимКонтакта.ЛюбойКонтакт, "New editor component default");
            PrefabUtility.SaveAsPrefabAsset(root, asset);
            string path = Path.Combine(Application.dataPath, name);
            string yaml = File.ReadAllText(path);
            int removed = 0;
            yaml = Regex.Replace(yaml, @"(?m)^  (?<key>""[^""]+""|[^ :]+):[^\r\n]*\r?\n", line =>
            {
                string key = Regex.Unescape(line.Groups["key"].Value.Trim('"'));
                if (key != "_версияРежима" && key != "_режимКонтакта") return line.Value;
                removed++;
                return "";
            });
            Check(removed == 2, "Expected two serialized mode fields");
            File.WriteAllText(path, yaml);
            AssetDatabase.ImportAsset(asset, ImportAssetOptions.ForceUpdate);
            var loaded = AssetDatabase.LoadAssetAtPath<GameObject>(asset).GetComponent<Касание>();
            Check(loaded.режимКонтакта == Касание.РежимКонтакта.ПересечениеЗоны, "Legacy prefab trigger mode");
            Debug.Log("RUNITY_STAGE127_CONTACT_LEGACY_PASS");
        }
        finally
        {
            Object.DestroyImmediate(root);
            AssetDatabase.DeleteAsset(asset);
        }
    }

    public static IEnumerator Run()
    {
        Check(Application.isPlaying && Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/"),
            "Use Play Mode in the isolated validation project.");
        var zone = new GameObject("Contact 3D");
        var body = new GameObject("Visitor 3D");
        var flatZone = new GameObject("Contact 2D");
        var flatBody = new GameObject("Visitor 2D");
        try
        {
            zone.transform.position = new Vector3(700, 700, 700);
            body.transform.position = zone.transform.position;
            var trigger = zone.AddComponent<BoxCollider>();
            trigger.size = Vector3.one * 4;
            trigger.isTrigger = true;
            var second = zone.AddComponent<SphereCollider>();
            second.radius = 2;
            second.isTrigger = true;
            var touch = zone.AddComponent<Касание>();
            Check(touch.режимКонтакта == Касание.РежимКонтакта.ЛюбойКонтакт, "New 3D component default");
            var rb = body.AddComponent<Rigidbody>();
            rb.useGravity = false;
            rb.constraints = RigidbodyConstraints.FreezeAll;
            body.AddComponent<BoxCollider>();
            var child = new GameObject("Second shape");
            child.transform.SetParent(body.transform, false);
            child.AddComponent<SphereCollider>();
            Physics.SyncTransforms();
            yield return Steps();
            Check((int)touch.сколькоВнутри == 1 && (int)touch.входов == 1, "Compound trigger enter once");
            touch.режимКонтакта = Касание.РежимКонтакта.ПересечениеЗоны;
            touch.режимКонтакта = Касание.РежимКонтакта.ЛюбойКонтакт;
            Check((int)touch.сколькоВнутри == 1 && (int)touch.входов == 1,
                "Changing between accepted modes must preserve the existing contact");
            touch.режимКонтакта = Касание.РежимКонтакта.ФизическоеСтолкновение;
            Check((int)touch.сколькоВнутри == 0, "Trigger excluded after mode change");
            touch.режимКонтакта = Касание.РежимКонтакта.ПересечениеЗоны;
            Check((int)touch.сколькоВнутри == 1, "Existing trigger restored after mode change");
            child.SetActive(false);
            yield return Steps();
            Check((int)touch.сколькоВнутри == 1, "One remaining shape keeps contact");
            body.SetActive(false);
            yield return Steps();
            Check((int)touch.сколькоВнутри == 0, "Disabled body removed");
            body.SetActive(true);
            yield return Steps();
            Check((int)touch.сколькоВнутри == 1, "Reactivated body entered");
            trigger.enabled = false;
            Object.Destroy(second);
            yield return Steps();
            Check((int)touch.сколькоВнутри == 0, "Disabled or destroyed local shapes removed");

            flatZone.transform.position = new Vector3(800, 800, 0);
            flatBody.transform.position = flatZone.transform.position;
            var solid = flatZone.AddComponent<BoxCollider2D>();
            solid.size = Vector2.one * 4;
            var distant = new GameObject("Distant solid");
            distant.transform.SetParent(flatZone.transform, false);
            distant.transform.localPosition = Vector3.right * 20;
            distant.AddComponent<BoxCollider2D>();
            var flatTouch = flatZone.AddComponent<Касание>();
            var rb2 = flatBody.AddComponent<Rigidbody2D>();
            rb2.gravityScale = 0;
            rb2.constraints = RigidbodyConstraints2D.FreezeAll;
            flatBody.AddComponent<CircleCollider2D>();
            Physics2D.SyncTransforms();
            yield return Steps();
            Check((int)flatTouch.сколькоВнутри == 1, "2D solid collision");
            flatTouch.режимКонтакта = Касание.РежимКонтакта.ПересечениеЗоны;
            Check((int)flatTouch.сколькоВнутри == 0, "2D solid excluded from trigger mode");
            flatTouch.режимКонтакта = Касание.РежимКонтакта.ФизическоеСтолкновение;
            Check((int)flatTouch.сколькоВнутри == 1, "2D collision restored");
            solid.enabled = false;
            yield return Steps();
            Check((int)flatTouch.сколькоВнутри == 0, "Disabled local solid removed while another shape remains");
            solid.enabled = true;
            yield return Steps();
            Check((int)flatTouch.сколькоВнутри == 1, "Re-enabled local solid entered");
            Object.Destroy(flatBody);
            yield return Steps();
            Check((int)flatTouch.сколькоВнутри == 0, "Destroyed 2D body removed");

            trigger.enabled = true;
            trigger.isTrigger = false;
            touch.режимКонтакта = Касание.РежимКонтакта.ФизическоеСтолкновение;
            touch.теги = new Теги("Player");
            rb.WakeUp();
            yield return Steps();
            Check((int)touch.сколькоВнутри == 0, "3D collision rejected by tag");
            body.SetActive(false);
            yield return Steps();
            body.tag = "Player";
            body.SetActive(true);
            rb.WakeUp();
            yield return Steps();
            Check((int)touch.сколькоВнутри == 1, "3D collision accepted by tag");

            solid.isTrigger = true;
            flatTouch.режимКонтакта = Касание.РежимКонтакта.ПересечениеЗоны;
            flatBody = new GameObject("2D trigger visitor");
            flatBody.transform.position = flatZone.transform.position;
            flatBody.AddComponent<Rigidbody2D>().gravityScale = 0;
            flatBody.AddComponent<CircleCollider2D>();
            Physics2D.SyncTransforms();
            yield return Steps();
            Check((int)flatTouch.сколькоВнутри == 1, "2D trigger overlap");
            Debug.Log("RUNITY_STAGE127_CONTACT_PASS");
        }
        finally
        {
            Object.Destroy(zone);
            Object.Destroy(body);
            Object.Destroy(flatZone);
            if (flatBody != null) Object.Destroy(flatBody);
        }
    }
}
#endif
