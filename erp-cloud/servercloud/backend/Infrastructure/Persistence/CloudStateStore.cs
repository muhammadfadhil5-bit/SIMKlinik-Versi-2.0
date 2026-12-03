using System.Text.Json;
using System.Text.Json.Nodes;

namespace ServerCloud.Api.Infrastructure.Persistence;

/// <summary>
/// Penyimpanan transisi Cloud ERP. Membaca cloud_state.json yang selama ini dipakai Node,
/// sehingga API .NET dapat diuji dengan data yang sama sebelum migrasi MySQL selesai.
/// Semua perubahan ditulis atomik agar antrean sinkron cabang tidak kehilangan data.
/// </summary>
public sealed class CloudStateStore(IHostEnvironment environment, IConfiguration configuration)
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    // Tidak berbagi file dengan Node selama masa parallel-run: serialisasi prototipe C# lama
    // menggunakan PascalCase, sedangkan Node memakai camelCase. Cutover dilakukan setelah parity test.
    // Saat Cloud dijalankan lewat launcher SimFaskes, lokasi kerja ERP bisa berada
    // di folder yang diproteksi Windows. Path opsional ini menempatkan state runtime
    // di .erp-run yang writable; snapshot sumber tetap tidak disentuh.
    private readonly string _stateFile = configuration["CloudState:Path"]
        ?? Path.Combine(environment.ContentRootPath, "Data", "cloud_state.dotnet.json");
    private JsonObject? _state;

    public async Task<T> ReadAsync<T>(Func<JsonObject, T> query)
    {
        await _gate.WaitAsync();
        try { return query(await LoadAsync()); }
        finally { _gate.Release(); }
    }

    public async Task<T> WriteAsync<T>(Func<JsonObject, T> command)
    {
        await _gate.WaitAsync();
        try
        {
            var state = await LoadAsync();
            var result = command(state);
            await SaveAsync(state);
            return result;
        }
        finally { _gate.Release(); }
    }

    private async Task<JsonObject> LoadAsync()
    {
        if (_state is not null) return _state;
        Directory.CreateDirectory(Path.GetDirectoryName(_stateFile)!);
        if (!File.Exists(_stateFile))
        {
            // Repository hanya menyertakan snapshot contoh. Saat clone baru pertama
            // dijalankan, buat salinan runtime lokal agar contoh di Git tidak ikut berubah.
            var contoh = Path.Combine(environment.ContentRootPath, "Data", "cloud_state.example.json");
            if (!File.Exists(contoh))
                throw new InvalidOperationException("State .NET belum diinisialisasi dari snapshot Cloud ERP.");
            File.Copy(contoh, _stateFile);
        }
        var json = await File.ReadAllTextAsync(_stateFile);
        _state = JsonNode.Parse(json)?.AsObject() ?? throw new InvalidOperationException("Data Cloud ERP tidak valid.");
        return _state;
    }

    private async Task SaveAsync(JsonObject state)
    {
        var temporary = _stateFile + ".new";
        var json = state.ToJsonString(new JsonSerializerOptions { WriteIndented = true });
        await File.WriteAllTextAsync(temporary, json);
        File.Move(temporary, _stateFile, true);
    }
}
