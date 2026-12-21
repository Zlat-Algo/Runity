// Copy to Assets/Editor in a verification project under RunityTemp. Run with -executeMethod Stage045WindowChecks.Run.
using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
public static class Stage045WindowChecks
{
    static readonly BindingFlags F = BindingFlags.Instance | BindingFlags.NonPublic | BindingFlags.Public;
    static void Check(bool ok, string message) { if (!ok) throw new Exception(message); }
    static void Call(object o, string name, params object[] args) => o.GetType().GetMethod(name,F).Invoke(o,args);
    public static void Run() {
        if (!Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/")) throw new Exception("Use a separate verification project in RunityTemp.");
        GameObject model = null; EditorWindow window = null;
        try
        {
            foreach (string guid in AssetDatabase.FindAssets("t:Model", new[]{"Packages/com.zlatalgo.runity/Runtime/Персонажи"}))
            {
                var asset = AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                var animator = asset != null ? asset.GetComponentInChildren<Animator>(true) : null;
                if (animator == null || animator.avatar == null || !animator.avatar.isValid || !animator.avatar.isHuman) continue;
                model = UnityEngine.Object.Instantiate(asset); break;
            }
            Check(model != null, "No humanoid");
            window = EditorWindow.GetWindow<РедакторАнимацийГуманоидов>(typeof(SceneView));
            var animatorInstance = model.GetComponentInChildren<Animator>(true);
            typeof(РедакторАнимацийГуманоидов).GetField("гуманоид", F).SetValue(window, animatorInstance);
            Call(window,"Новая");
            var editorType=typeof(РедакторАнимацийГуманоидов);
            var mode=editorType.GetField("режим",F);
            var joint=Enum.Parse(mode.FieldType,"Сустав");
            editorType.GetMethod("ВыбратьЧасть",F).Invoke(window,new object[]{4});
            mode.SetValue(window,joint);
            editorType.GetMethod("ВыбратьЧасть",F).Invoke(window,new object[]{4});
            Check(mode.GetValue(window).Equals(joint),"Joint mode on same part");
            editorType.GetMethod("ВыбратьЧасть",F).Invoke(window,new object[]{3});
            Check(mode.GetValue(window).Equals(joint),"Joint mode on another limb");
            editorType.GetMethod("ВыбратьЧасть",F).Invoke(window,new object[]{2});
            Check(!mode.GetValue(window).Equals(joint),"Joint mode on head");
            mode.SetValue(window,Enum.Parse(mode.FieldType,"Положение"));
            var doc = (РедактированиеКлипа)typeof(РедакторАнимацийГуманоидов).GetField("документ",F).GetValue(window);
            Check(doc != null && doc.Изменён && doc.КлючевыеКадры().Length >= 2, "New clip");
            Call(window,"Перейти",12); Call(window,"СкопироватьПозу"); Call(window,"ВставитьПозу");
            Check(doc.КлючевыеКадры().Contains(12), "Paste pose");
            Call(window,"Отмена",false); Check(!doc.КлючевыеКадры().Contains(12), "Undo");
            Call(window,"ПодготовитьПросмотр");
            var type=typeof(РедакторАнимацийГуманоидов);
            var view=type.GetField("preview",F).GetValue(window);
            var boneMethod=view.GetType().GetMethod("Кость");
            var hand=(Transform)boneMethod.Invoke(view,new object[]{HumanBodyBones.RightHand});
            Vector3 initial=hand.position;
            type.GetField("часть",F).SetValue(window,4);
            type.GetField("цельГотова",F).SetValue(window,false);
            Call(window,"ПодготовитьЦель");
            var goal=(НастройкиИКАнимации.Цель)type.GetField("цель",F).GetValue(window);
            goal.положение+=new Vector3(.12f,.25f,.08f);
            type.GetField("цель",F).SetValue(window,goal);
            Call(window,"ЗаписатьЦель");
            Call(window,"ПодготовитьПросмотр");
            Check(doc.КлючевыеКадры().Contains(12), "IK key");
            Check(Vector3.Distance(initial,hand.position)>.01f, "IK hand movement");
            Debug.Log("STAGE045_IK_PASS");
            // Команды шкалы и горячих клавиш используют эти же обработчики.
            type.GetField("выбранный",F).SetValue(window,12);
            Call(window,"Копировать");
            Call(window,"Перейти",0);
            int version=doc.Версия, prompts=0;
            var confirm=type.GetField("подтверждениеВставки",F);
            confirm.SetValue(window,new Func<string,string,bool>((a,b)=>{prompts++; return false;}));
            Call(window,"Вставить");
            Check(prompts==1 && doc.Версия==version,"Cancel key overwrite");
            confirm.SetValue(window,new Func<string,string,bool>((a,b)=>{prompts++; return true;}));
            Call(window,"Вставить");
            Check(prompts==2 && doc.ИК.ключи.Any(k=>k.кадр==0 && k.цели.Count>0),"Paste IK key");
            Call(window,"Отмена",false);
            Check(doc.Версия==version && !doc.ИК.ключи.Any(k=>k.кадр==0),"Undo key overwrite");
            Call(window,"ПодготовитьПросмотр");
            Call(window,"СкопироватьПозу");
            confirm.SetValue(window,new Func<string,string,bool>((a,b)=>{prompts++; return false;}));
            Call(window,"ВставитьПозу");
            Check(prompts==3 && doc.Версия==version,"Cancel pose overwrite");
            confirm.SetValue(window,new Func<string,string,bool>((a,b)=>true));
            Call(window,"ВставитьПозу");
            Check(doc.Версия!=version,"Paste pose");
            Call(window,"Отмена",false);
            Check(doc.Версия==version,"Undo pose overwrite");
            Call(window,"ПодготовитьПросмотр");
            Check(typeof(РедакторАнимацийГуманоидов).GetField("preview",F).GetValue(window) != null, "Preview");
            var docked = typeof(EditorWindow).GetProperty("docked",F);
            Debug.Log("STAGE045_DOCKED=" + (docked != null ? docked.GetValue(window).ToString() : "unavailable"));
            window.maximized = true; Debug.Log("STAGE045_MAXIMIZED=" + window.maximized);
            window.maximized = false;
            ((РедакторАнимацийГуманоидов)window).DiscardChanges();
            Debug.Log("STAGE045_PASS");
        }
        catch (Exception e) { Debug.LogException(e); EditorApplication.Exit(1); return; }
        finally { if(window != null) window.Close(); if(model != null) UnityEngine.Object.DestroyImmediate(model); }
        EditorApplication.Exit(0);
    }
}
