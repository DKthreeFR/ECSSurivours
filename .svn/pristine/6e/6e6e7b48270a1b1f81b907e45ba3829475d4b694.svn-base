using System;
using Fantasy.Async;
using Fantasy.Network;
using Fantasy.Network.Interface;

namespace Fantasy;

/// <summary>
/// 最小 RPC 验证入口：接收 Unity 的测试请求，并由 Fantasy 自动返回填写后的响应。
/// </summary>
public sealed class C2G_TestRequestHandler : MessageRPC<C2G_TestRequest, G2C_TestResponse>
{
    protected override async FTask Run(Session session, C2G_TestRequest request, G2C_TestResponse response, Action reply)
    {
        Log.Info($"[FantasyNetTest] Received C2G_TestRequest: Tag={request.Tag}");
        response.Tag = $"Server received: {request.Tag}";
        await FTask.CompletedTask;
    }
}
