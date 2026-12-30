#if UNITY_EDITOR
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;

internal static class Stage6BManualVisualCases
{
    const string Assets = "Assets/Stage6BManual/";

    internal static void Configure(Component component, GameObject reference, bool detailed)
    {
        switch (component)
        {
            case АниматорИгрока player when detailed:
                var animator = player.gameObject.AddComponent<Animator>();
                animator.runtimeAnimatorController = AssetDatabase.LoadAssetAtPath<RuntimeAnimatorController>(Assets + "Manual.controller");
                var clip = AssetDatabase.LoadAssetAtPath<AnimationClip>(Assets + "Idle.anim");
                if (clip == null) throw new System.InvalidOperationException("The manual animation fixture is missing.");
                player.стоит.вид = ВидАнимации.Клип;
                player.стоит.клип = clip;
                player.бежит.вид = ВидАнимации.Клип;
                player.бежит.клип = clip;
                break;
            case ГруппаЭлементов group:
                group.режим = detailed ? РежимГруппы.Вертикально : РежимГруппы.Сеткой;
                group.поля = 8;
                if (detailed) group.подгонятьРазмерЭлементов = true;
                break;
            case Вода water:
                var volume = water.GetComponent<Collider>();
                if (volume == null) volume = water.gameObject.AddComponent<BoxCollider>();
                volume.isTrigger = true;
                water.подводныйПрофиль = AssetDatabase.LoadAssetAtPath<VolumeProfile>(Assets + "Underwater.asset");
                water.режимПереноса = РежимПереносаВоды.ПоНаправлениюВолн;
                water.рисоватьВолны = !detailed;
                water.скоростьПереноса = 2f;
                break;
            case Шарнир2D hinge:
                var joint = hinge.GetComponent<HingeJoint2D>();
                joint.connectedBody = reference.AddComponent<Rigidbody2D>();
                hinge.ограничитьУгол = detailed;
                if (detailed)
                {
                    hinge.минимальныйУгол = -45f;
                    hinge.максимальныйУгол = 90f;
                    hinge.вычислятьВторуюТочку = false;
                    hinge.втораяТочкаКрепления = new Vector2(0.5f, 0f);
                }
                break;
            case Касание touch:
                var shape = touch.gameObject.AddComponent<BoxCollider>();
                shape.isTrigger = detailed;
                touch.режимКонтакта = detailed ? Касание.РежимКонтакта.ПересечениеЗоны : Касание.РежимКонтакта.ЛюбойКонтакт;
                if (detailed)
                {
                    touch.пауза = 2f;
                    touch.прятатьНаПаузе = true;
                }
                break;
            case Частицы particles when detailed:
                particles.ПрименитьПресет(ПресетЧастиц.Искры);
                particles.оставлятьШлейф = true;
                break;
        }
    }
}
#endif
