using Microsoft.JSInterop;

namespace Tournee.Services;

public static class JsExtensions
{
    /// <summary>Demande une confirmation (boîte de dialogue du navigateur).</summary>
    public static ValueTask<bool> ConfirmAsync(this IJSRuntime js, string message) =>
        js.InvokeAsync<bool>("confirm", message);
}
