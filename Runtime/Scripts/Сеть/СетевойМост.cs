using Unity.Netcode;
using UnityEngine;

/// <summary>
/// Связь Сетевого объекта с сетью Unity. Добавляется сама, настраивать её не нужно
/// </summary>
[DisallowMultipleComponent]
[AddComponentMenu("")]
public class СетевойМост : NetworkBehaviour
{
    public override void OnNetworkSpawn()
    {
        if (TryGetComponent(out СетевойОбъект объект)) объект.ПриПоявленииВСети();
    }

    [Rpc(SendTo.Server, InvokePermission = RpcInvokePermission.Everyone)]
    internal void ЗапроситьСобытиеRpc(int номер, RpcParams параметры = default)
    {
        if (!IsServer || !ПравилаСети.РазрешёнЗапрос(параметры.Receive.SenderClientId,
            OwnerClientId, NetworkManager.ServerClientId)) return;
        if (TryGetComponent(out СетевойОбъект объект) && объект.ЕстьСобытие(номер))
            ВызватьУВсехRpc(номер);
    }

    [Rpc(SendTo.Everyone, InvokePermission = RpcInvokePermission.Server)]
    void ВызватьУВсехRpc(int номер, RpcParams параметры = default)
    {
        if (!ПравилаСети.РазрешенаРассылка(параметры.Receive.SenderClientId, NetworkManager.ServerClientId)) return;
        if (TryGetComponent(out СетевойОбъект объект)) объект.ВызватьЗдесь(номер);
    }
}
