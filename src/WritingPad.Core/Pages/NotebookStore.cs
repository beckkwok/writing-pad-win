using System.Text.Json;
using WritingPad.Core.Storage;

namespace WritingPad.Core.Pages;

public sealed record NotebookDefinition(
    string Id,
    string Title,
    int SortOrder,
    List<string> PageIds,
    DateTimeOffset CreatedAt,
    DateTimeOffset UpdatedAt);

public sealed class NotebookStore
{
    public const int CurrentSchemaVersion = 1;

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true
    };

    public int SchemaVersion { get; init; } = CurrentSchemaVersion;

    public List<NotebookDefinition> Notebooks { get; init; } = [];

    public NotebookDefinition? Find(string notebookId)
    {
        return Notebooks.FirstOrDefault(notebook => notebook.Id == notebookId);
    }

    public NotebookDefinition? FindByPage(string pageId)
    {
        return Notebooks.FirstOrDefault(notebook => notebook.PageIds.Contains(pageId));
    }

    public NotebookDefinition Create(string title, DateTimeOffset now)
    {
        var normalizedTitle = NormalizeTitle(title);
        EnsureUniqueTitle(normalizedTitle, null);
        var notebook = new NotebookDefinition(
            Guid.NewGuid().ToString("N"),
            normalizedTitle,
            Notebooks.Count == 0 ? 0 : Notebooks.Max(item => item.SortOrder) + 1,
            [],
            now,
            now);
        Notebooks.Add(notebook);
        return notebook;
    }

    public NotebookDefinition Rename(string notebookId, string title, DateTimeOffset now)
    {
        var notebook = Find(notebookId)
            ?? throw new KeyNotFoundException($"Notebook {notebookId} was not found.");
        var normalizedTitle = NormalizeTitle(title);
        EnsureUniqueTitle(normalizedTitle, notebookId);
        var updated = notebook with
        {
            Title = normalizedTitle,
            UpdatedAt = now
        };
        Replace(updated);
        return updated;
    }

    public bool Delete(string notebookId)
    {
        return Notebooks.RemoveAll(notebook => notebook.Id == notebookId) > 0;
    }

    public NotebookDefinition? MovePage(string pageId, string? notebookId, DateTimeOffset now)
    {
        foreach (var notebook in Notebooks.ToList())
        {
            if (!notebook.PageIds.Contains(pageId))
            {
                continue;
            }

            var updated = notebook with
            {
                PageIds = notebook.PageIds.Where(id => id != pageId).ToList(),
                UpdatedAt = now
            };
            Replace(updated);
        }

        if (notebookId is null)
        {
            return null;
        }

        var target = Find(notebookId)
            ?? throw new KeyNotFoundException($"Notebook {notebookId} was not found.");
        if (target.PageIds.Contains(pageId))
        {
            return target;
        }

        var moved = target with
        {
            PageIds = [.. target.PageIds, pageId],
            UpdatedAt = now
        };
        Replace(moved);
        return moved;
    }

    public IReadOnlyList<NotebookDefinition> Reorder(IEnumerable<string> notebookIds, DateTimeOffset now)
    {
        var order = notebookIds.ToList();
        if (order.Count != Notebooks.Count || order.Distinct().Count() != order.Count)
        {
            throw new ArgumentException("Notebook order must contain every notebook exactly once.", nameof(notebookIds));
        }

        for (var index = 0; index < order.Count; index++)
        {
            var notebook = Find(order[index])
                ?? throw new KeyNotFoundException($"Notebook {order[index]} was not found.");
            Replace(notebook with { SortOrder = index, UpdatedAt = now });
        }

        return Notebooks.OrderBy(notebook => notebook.SortOrder).ToList();
    }

    public static async Task<NotebookStore> LoadAsync(string path)
    {
        if (!File.Exists(path))
        {
            return new NotebookStore();
        }

        await using var stream = File.OpenRead(path);
        var store = await JsonSerializer.DeserializeAsync<NotebookStore>(stream, JsonOptions)
            ?? new NotebookStore();
        if (store.SchemaVersion > CurrentSchemaVersion)
        {
            throw new InvalidDataException(
                $"Notebook store schema {store.SchemaVersion} is newer than supported version " +
                $"{CurrentSchemaVersion}.");
        }

        return store;
    }

    public async Task SaveAsync(string path)
    {
        var directory = Path.GetDirectoryName(path);
        if (!string.IsNullOrWhiteSpace(directory))
        {
            Directory.CreateDirectory(directory);
        }

        await using var stream = File.Create(path);
        await JsonSerializer.SerializeAsync(stream, this, JsonOptions);
    }

    private void Replace(NotebookDefinition notebook)
    {
        var index = Notebooks.FindIndex(candidate => candidate.Id == notebook.Id);
        if (index >= 0)
        {
            Notebooks[index] = notebook;
        }
    }

    private static string NormalizeTitle(string title)
    {
        var normalized = title.Trim();
        if (normalized.Length == 0)
        {
            throw new ArgumentException("Notebook title cannot be empty.", nameof(title));
        }

        return normalized;
    }

    private void EnsureUniqueTitle(string title, string? exceptNotebookId)
    {
        if (Notebooks.Any(notebook =>
                notebook.Id != exceptNotebookId
                && notebook.Title.Equals(title, StringComparison.OrdinalIgnoreCase)))
        {
            throw new InvalidOperationException($"A notebook titled '{title}' already exists.");
        }
    }
}
