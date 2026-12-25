using System.Net;
using System.Net.Http.Json;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.DependencyInjection;

namespace Api.Tests;

// Runs the real API in memory, with a fake store in place of PostgreSQL.
public sealed class NotesApiTests : IDisposable
{
    private readonly FakeNoteStore _store = new();
    private readonly WebApplicationFactory<Program> _factory;
    private readonly HttpClient _client;

    public NotesApiTests()
    {
        _factory = new WebApplicationFactory<Program>().WithWebHostBuilder(builder =>
            builder.ConfigureTestServices(services => services.AddSingleton<INoteStore>(_store)));
        _client = _factory.CreateClient();
    }

    public void Dispose()
    {
        _client.Dispose();
        _factory.Dispose();
    }

    [Fact]
    public async Task Added_note_is_trimmed_and_listed()
    {
        var response = await _client.PostAsJsonAsync("/api/notes", new { text = "  hello  " });

        Assert.Equal(HttpStatusCode.Created, response.StatusCode);
        var notes = await _client.GetFromJsonAsync<List<Note>>("/api/notes");
        Assert.Equal("hello", Assert.Single(notes!).Text);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public async Task Empty_note_is_rejected(string? text)
    {
        var response = await _client.PostAsJsonAsync("/api/notes", new { text });

        Assert.Equal(HttpStatusCode.BadRequest, response.StatusCode);
        Assert.Empty(_store.Notes);
    }

    [Theory]
    [InlineData(NewNote.MaxLength, HttpStatusCode.Created)]
    [InlineData(NewNote.MaxLength + 1, HttpStatusCode.BadRequest)]
    public async Task Note_length_is_limited(int length, HttpStatusCode expected)
    {
        var response = await _client.PostAsJsonAsync("/api/notes", new { text = new string('a', length) });

        Assert.Equal(expected, response.StatusCode);
    }

    [Fact]
    public async Task Deleting_a_note_removes_it_and_a_second_delete_returns_404()
    {
        await _client.PostAsJsonAsync("/api/notes", new { text = "temporary" });
        var id = Assert.Single(_store.Notes).Id;

        Assert.Equal(HttpStatusCode.NoContent, (await _client.DeleteAsync($"/api/notes/{id}")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await _client.DeleteAsync($"/api/notes/{id}")).StatusCode);
    }

    [Theory]
    [InlineData(true, HttpStatusCode.OK)]
    [InlineData(false, HttpStatusCode.ServiceUnavailable)]
    public async Task Health_reflects_the_database(bool ready, HttpStatusCode expected)
    {
        _store.Ready = ready;

        Assert.Equal(expected, (await _client.GetAsync("/api/health")).StatusCode);
    }

    private sealed class FakeNoteStore : INoteStore
    {
        public List<Note> Notes { get; } = [];
        public bool Ready { get; set; } = true;

        public Task<bool> IsReadyAsync(CancellationToken ct) => Task.FromResult(Ready);

        public Task<IReadOnlyList<Note>> ListAsync(CancellationToken ct) =>
            Task.FromResult<IReadOnlyList<Note>>(Notes);

        public Task<Note> AddAsync(string text, CancellationToken ct)
        {
            var note = new Note(Notes.Count + 1, text, DateTime.UtcNow);
            Notes.Add(note);
            return Task.FromResult(note);
        }

        public Task<bool> DeleteAsync(long id, CancellationToken ct) =>
            Task.FromResult(Notes.RemoveAll(n => n.Id == id) > 0);
    }
}
