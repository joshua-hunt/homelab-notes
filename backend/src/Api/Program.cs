using Api;
using Npgsql;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddSingleton(_ =>
    NpgsqlDataSource.Create(builder.Configuration.GetConnectionString("Notes")
        ?? throw new InvalidOperationException("Connection string 'Notes' is not set.")));
builder.Services.AddSingleton<INoteStore, PostgresNoteStore>();

var app = builder.Build();

app.MapGet("/api/health", async (INoteStore store, CancellationToken ct) =>
    await store.IsReadyAsync(ct)
        ? Results.Ok(new { status = "ok" })
        : Results.Json(new { status = "database unavailable" }, statusCode: 503));

app.MapGet("/api/notes", (INoteStore store, CancellationToken ct) => store.ListAsync(ct));

app.MapPost("/api/notes", async (NewNote input, INoteStore store, CancellationToken ct) =>
{
    var text = input.Text?.Trim();
    if (string.IsNullOrEmpty(text) || text.Length > NewNote.MaxLength)
    {
        return Results.BadRequest(new { error = $"Text must be 1 to {NewNote.MaxLength} characters." });
    }

    var note = await store.AddAsync(text, ct);
    return Results.Created($"/api/notes/{note.Id}", note);
});

app.MapDelete("/api/notes/{id:long}", async (long id, INoteStore store, CancellationToken ct) =>
    await store.DeleteAsync(id, ct) ? Results.NoContent() : Results.NotFound());

app.Run();

// Lets the test project start the app.
public partial class Program;
