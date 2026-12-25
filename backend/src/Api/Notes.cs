using Npgsql;

namespace Api;

public record Note(long Id, string Text, DateTime CreatedAt);

public record NewNote(string? Text)
{
    public const int MaxLength = 500;
}

public interface INoteStore
{
    Task<bool> IsReadyAsync(CancellationToken ct);
    Task<IReadOnlyList<Note>> ListAsync(CancellationToken ct);
    Task<Note> AddAsync(string text, CancellationToken ct);
    Task<bool> DeleteAsync(long id, CancellationToken ct);
}

public class PostgresNoteStore(NpgsqlDataSource db, ILogger<PostgresNoteStore> logger) : INoteStore
{
    public async Task<bool> IsReadyAsync(CancellationToken ct)
    {
        try
        {
            await using var command = db.CreateCommand("SELECT 1");
            await command.ExecuteScalarAsync(ct);
            return true;
        }
        catch (NpgsqlException ex)
        {
            logger.LogWarning(ex, "Database health check failed");
            return false;
        }
    }

    public async Task<IReadOnlyList<Note>> ListAsync(CancellationToken ct)
    {
        await using var command = db.CreateCommand(
            "SELECT id, text, created_at FROM notes ORDER BY id DESC LIMIT 100");
        await using var reader = await command.ExecuteReaderAsync(ct);

        var notes = new List<Note>();
        while (await reader.ReadAsync(ct))
        {
            notes.Add(new Note(reader.GetInt64(0), reader.GetString(1), reader.GetDateTime(2)));
        }

        return notes;
    }

    public async Task<Note> AddAsync(string text, CancellationToken ct)
    {
        await using var command = db.CreateCommand(
            "INSERT INTO notes (text) VALUES ($1) RETURNING id, text, created_at");
        command.Parameters.Add(new NpgsqlParameter { Value = text });

        await using var reader = await command.ExecuteReaderAsync(ct);
        await reader.ReadAsync(ct);
        return new Note(reader.GetInt64(0), reader.GetString(1), reader.GetDateTime(2));
    }

    public async Task<bool> DeleteAsync(long id, CancellationToken ct)
    {
        await using var command = db.CreateCommand("DELETE FROM notes WHERE id = $1");
        command.Parameters.Add(new NpgsqlParameter { Value = id });
        return await command.ExecuteNonQueryAsync(ct) > 0;
    }
}
