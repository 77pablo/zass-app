namespace Zass.Infraestructura.Fondo;

/// <summary>
/// Una señal que despierta a un trabajo de fondo que está en reposo. Quien espera recuerda la
/// última marca que vio ANTES de trabajar: así una marca que llega mientras trabaja no se pierde.
/// </summary>
public sealed class Pulso
{
    private readonly object _candado = new();
    private long _marca;
    private TaskCompletionSource _siguiente = Nuevo();

    public long Marca { get { lock (_candado) return _marca; } }

    public void Marcar()
    {
        TaskCompletionSource avisar;
        lock (_candado)
        {
            _marca++;
            avisar = _siguiente;
            _siguiente = Nuevo();
        }
        avisar.TrySetResult();
    }

    /// <summary>Vuelve en cuanto haya una marca posterior a <paramref name="vista"/>, o al cumplirse el plazo.</summary>
    public async Task EsperarAsync(long vista, TimeSpan plazo, CancellationToken ct)
    {
        Task siguiente;
        lock (_candado)
        {
            if (_marca != vista) return;
            siguiente = _siguiente.Task;
        }
        try { await siguiente.WaitAsync(plazo, ct); }
        catch (TimeoutException) { /* se cumplió el plazo sin novedades */ }
    }

    // Asíncrona a propósito: sin esto, quien espera seguiría corriendo dentro de la petición que marcó.
    private static TaskCompletionSource Nuevo() => new(TaskCreationOptions.RunContinuationsAsynchronously);
}

/// <summary>
/// Las dos señales de los trabajos de fondo. Son de ESTE proceso: con varias réplicas, un aviso
/// lo despacha la réplica que lo encoló o, si ella cae, cualquiera al llegar su reposo.
/// </summary>
public sealed class PulsosDeFondo
{
    /// <summary>Alguien usó la API: puede haber trabajo vencido, y la base ya está despierta.</summary>
    public Pulso Uso { get; } = new();

    /// <summary>Puede haber avisos nuevos en la cola (correo o push).</summary>
    public Pulso Avisos { get; } = new();

    public void MarcarUso()
    {
        Uso.Marcar();
        Avisos.Marcar();
    }
}
