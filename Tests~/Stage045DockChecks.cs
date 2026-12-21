// Copy to Assets/Editor in a verification project under RunityTemp. Run with -executeMethod Stage045DockChecks.Run.
using System;
using System.Linq;
using System.Reflection;
using UnityEditor;
using UnityEngine;
public sealed class Stage045DockWindow : РедакторАнимацийГуманоидов
{
    public static int Repaints;
    protected override void OnGUI() { base.OnGUI(); if(Event.current.type == EventType.Repaint) Repaints++; }
}
public static class Stage045DockChecks
{
    static Stage045DockWindow w; static GameObject model; static int stage; static double next, deadline;
    const BindingFlags F = BindingFlags.Instance | BindingFlags.Public | BindingFlags.NonPublic;
    public static void Run() {
        if (!Application.dataPath.Replace('\\', '/').Contains("/RunityTemp/")) throw new Exception("Use a separate verification project in RunityTemp.");
        deadline=EditorApplication.timeSinceStartup+90;
        EditorApplication.update+=Tick;
    }
    static void Tick()
    {
        if(EditorApplication.isCompiling || EditorApplication.isUpdating) return;
        try
        {
            if(EditorApplication.timeSinceStartup>deadline) throw new Exception("Dock check timed out at "+stage);
            if(EditorApplication.timeSinceStartup<next) return;
            if(stage==0)
            {
                foreach(string guid in AssetDatabase.FindAssets("t:Model",new[]{"Packages/com.zlatalgo.runity/Runtime/Персонажи"}))
                {
                    var a=AssetDatabase.LoadAssetAtPath<GameObject>(AssetDatabase.GUIDToAssetPath(guid));
                    var anim=a!=null?a.GetComponentInChildren<Animator>(true):null;
                    if(anim!=null && anim.avatar!=null && anim.avatar.isValid && anim.avatar.isHuman) {model=UnityEngine.Object.Instantiate(a);break;}
                }
                if(model==null) throw new Exception("No humanoid");
                var scene=EditorWindow.GetWindow<SceneView>();
                var parent=typeof(EditorWindow).GetField("m_Parent",F).GetValue(scene);
                var add=parent.GetType().GetMethods(F).First(m=>m.Name=="AddTab" && m.GetParameters().Any(p=>p.ParameterType==typeof(EditorWindow)));
                w=ScriptableObject.CreateInstance<Stage045DockWindow>();
                var args=add.GetParameters().Select(p=>p.ParameterType==typeof(EditorWindow)?(object)w:p.ParameterType==typeof(bool)?true:p.ParameterType==typeof(int)?0:p.DefaultValue).ToArray();
                add.Invoke(parent,args);
                typeof(РедакторАнимацийГуманоидов).GetField("гуманоид",F).SetValue(w,model.GetComponentInChildren<Animator>(true));
                typeof(РедакторАнимацийГуманоидов).GetMethod("Новая",F).Invoke(w,null);
                w.Focus(); w.Repaint(); stage=1; next=EditorApplication.timeSinceStartup+4; return;
            }
            if(stage==1)
            {
                var dock=typeof(EditorWindow).GetProperty("docked",F);
                if(dock==null || !(bool)dock.GetValue(w)) throw new Exception("Not docked");
                Debug.Log("STAGE045_DOCK_REPAINTS="+Stage045DockWindow.Repaints);
                if(Stage045DockWindow.Repaints<1) throw new Exception("No docked repaint");
                w.maximized=true; w.Repaint(); stage=2; next=EditorApplication.timeSinceStartup+4; return;
            }
            if(stage==2)
            {
                w=Resources.FindObjectsOfTypeAll<Stage045DockWindow>().FirstOrDefault(v=>v.maximized) ?? w;
                if(!w.maximized) throw new Exception("Not maximized");
                Debug.Log("STAGE045_MAX_REPAINTS="+Stage045DockWindow.Repaints);
                w.maximized=false; w.Repaint(); stage=3; next=EditorApplication.timeSinceStartup+2; return;
            }
            w=Resources.FindObjectsOfTypeAll<Stage045DockWindow>().FirstOrDefault(v=>v.docked) ?? w;
            Debug.Log("STAGE045_DOCK_PASS");
            ((РедакторАнимацийГуманоидов)w).DiscardChanges(); w.Close();
            UnityEngine.Object.DestroyImmediate(model);
            EditorApplication.update-=Tick; EditorApplication.Exit(0);
        }
        catch(Exception e)
        {
            Debug.LogException(e); EditorApplication.update-=Tick;
            if(w!=null){ ((РедакторАнимацийГуманоидов)w).DiscardChanges(); w.Close(); }
            if(model!=null) UnityEngine.Object.DestroyImmediate(model);
            EditorApplication.Exit(1);
        }
    }
}