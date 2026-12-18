using Application.Interfaces;
using Microsoft.Extensions.DependencyInjection;

namespace Adapter.Fake;

public static class DependencyInjection
{
    public static IServiceCollection AddFakeLkdrAdapter(this IServiceCollection s)
    {
        s.AddSingleton<ILkdrAuthenticator, FakeLkdrAuthenticator>();
        s.AddSingleton<IReceiptSource, DemoReceiptSource>();
        return s;
    }
}