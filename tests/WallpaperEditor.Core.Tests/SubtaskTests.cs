using WallpaperEditor.Core.Monitors;
using WallpaperEditor.Core.Projects;
using WallpaperEditor.Core.Wallpapers;

namespace WallpaperEditor.Core.Tests;

public sealed class SubtaskTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory("we-subtasks-").FullName;
    private readonly ProjectFolder _project;
    private readonly ProjectEditor _editor;
    private readonly string _list;

    public SubtaskTests()
    {
        var background = Path.Combine(_root, "montanha.jpg");
        File.WriteAllText(background, "background");

        _project = ProjectFolder.Create(Path.Combine(_root, "Mesa"), "Mesa", new PixelSize(2560, 1080), background, FitMode.Fill);
        _editor = new ProjectEditor(_project);
        _list = _editor.AddChecklist("Mudança", new ItemRect(0, 0, 400, 300)).Id;
    }

    private IReadOnlyList<ChecklistEntry> Entries => _editor.Find<ChecklistItem>(_list)!.Entries;

    private string Shape => string.Join(" ", Entries.Select(e => $"{new string('>', e.Level)}{e.Text}{(e.Done ? "*" : string.Empty)}"));

    public void Dispose()
    {
        _project.Dispose();
        Directory.Delete(_root, recursive: true);
    }

    [Fact]
    public void A_subtask_goes_after_the_ones_the_task_already_has()
    {
        var a = Add("a");
        Add("b");
        var a1 = Sub(a, "a1");
        Sub(a1, "a11");
        Sub(a, "a2");

        Assert.Equal("a >a1 >>a11 >a2 b", Shape);
    }

    [Fact]
    public void There_are_three_levels_and_no_more()
    {
        var a11 = Sub(Sub(Add("a"), "a1"), "a11");

        Assert.Throws<InvalidOperationException>(() => _editor.AddSubtask(_list, a11, "too deep"));
    }

    [Fact]
    public void Marking_a_task_marks_everything_under_it_in_one_revision()
    {
        var a = Add("a");
        Sub(Sub(a, "a1"), "a11");
        Sub(a, "a2");
        var head = _project.Head;

        _editor.ToggleEntry(_list, a);

        Assert.Equal("a* >a1* >>a11* >a2*", Shape);
        Assert.Equal(head + 1, _project.Head);

        _editor.ToggleEntry(_list, a);
        Assert.Equal("a >a1 >>a11 >a2", Shape);
    }

    [Fact]
    public void The_last_subtask_marks_the_task_above_and_unmarking_one_unmarks_it()
    {
        var a = Add("a");
        var a1 = Sub(a, "a1");
        var a11 = Sub(a1, "a11");
        var a2 = Sub(a, "a2");

        _editor.ToggleEntry(_list, a11);
        Assert.Equal("a >a1* >>a11* >a2", Shape);
        Assert.True(ChecklistTree.IsPartial(Entries, 0));

        _editor.ToggleEntry(_list, a2);
        Assert.Equal("a* >a1* >>a11* >a2*", Shape);

        _editor.ToggleEntry(_list, a11);
        Assert.Equal("a >a1 >>a11 >a2*", Shape);
    }

    [Fact]
    public void A_new_subtask_unmarks_a_done_task_and_removing_the_open_one_marks_it_again()
    {
        var a = Add("a");
        _editor.ToggleEntry(_list, a);

        var a1 = Sub(a, "a1");
        Assert.Equal("a >a1", Shape);

        _editor.ToggleEntry(_list, a1);
        var a2 = Sub(a, "a2");
        _editor.RemoveEntry(_list, a2);
        Assert.Equal("a* >a1*", Shape);
    }

    [Fact]
    public void Removing_a_task_takes_its_subtasks_and_the_history_brings_them_back()
    {
        var a = Add("a");
        Sub(Sub(a, "a1"), "a11");
        Add("b");
        var before = _project.Head;

        _editor.RemoveEntry(_list, a);

        Assert.Equal("b", Shape);
        Assert.Contains("2 subtarefas", _project.ReadHistory()[0].Change!.Label);

        _editor.Revert(before);
        Assert.Equal("a >a1 >>a11 b", Shape);
    }

    [Fact]
    public void Indenting_takes_the_subtasks_along_and_stops_at_the_last_level()
    {
        Add("a");
        var b = Add("b");
        Sub(b, "b1");

        _editor.IndentEntry(_list, b);
        Assert.Equal("a >b >>b1", Shape);
        Assert.Equal(ChangeKinds.EntryLevelChanged, _project.ReadHistory()[0].Change!.Kind);

        var head = _project.Head;
        _editor.IndentEntry(_list, b);
        Assert.Equal(head, _project.Head);
    }

    [Fact]
    public void The_first_task_has_nothing_to_go_under()
    {
        var a = Add("a");
        var head = _project.Head;

        _editor.IndentEntry(_list, a);
        _editor.OutdentEntry(_list, a);

        Assert.Equal("a", Shape);
        Assert.Equal(head, _project.Head);
    }

    [Fact]
    public void Coming_up_a_level_keeps_the_order()
    {
        var a = Add("a");
        var a1 = Sub(a, "a1");
        Sub(a, "a2");

        _editor.OutdentEntry(_list, a1);

        Assert.Equal("a a1 >a2", Shape);
    }

    [Fact]
    public void Indenting_under_a_done_task_unmarks_it()
    {
        var a = Add("a");
        _editor.ToggleEntry(_list, a);
        var b = Add("b");

        _editor.IndentEntry(_list, b);

        Assert.Equal("a >b", Shape);
    }

    [Fact]
    public void Counts_are_of_the_subtasks_directly_under()
    {
        var a = Add("a");
        var a1 = Sub(a, "a1");
        Sub(a1, "a11");
        var a2 = Sub(a, "a2");
        Add("b");
        _editor.ToggleEntry(_list, a2);

        Assert.Equal((1, 2), ChecklistTree.Count(Entries, 0));
        Assert.Equal((0, 2), ChecklistTree.Count(Entries, -1));
    }

    [Fact]
    public void Levels_and_the_count_option_are_saved_and_left_out_when_unused()
    {
        var a = Add("a");
        var flat = File.ReadAllText(NewestRevision());
        Assert.DoesNotContain("\"level\"", flat);
        Assert.DoesNotContain("\"showCounts\"", flat);

        Sub(a, "a1");
        _editor.SetChecklistCounts(_list, true);

        var saved = _project.ReadRevision(_project.Head).Document.Items.OfType<ChecklistItem>().Single();
        Assert.True(saved.ShowCounts);
        Assert.Equal([0, 1], saved.Entries.Select(e => e.Level));
    }

    [Fact]
    public void Levels_that_make_no_tree_are_read_as_the_nearest_that_does()
    {
        ChecklistEntry[] edited = [new("a", "a", false, 2), new("b", "b", false, 5), new("c", "c", false, -1)];

        Assert.Equal([0, 1, 0], ChecklistTree.Normalize(edited).Select(e => e.Level));
    }

    private string NewestRevision() => Directory.GetFiles(Path.Combine(_root, "Mesa", "revisions"), "*.json").Order().Last();

    private string Add(string text)
    {
        _editor.AddEntry(_list, text);
        return Entries[^1].Id;
    }

    private string Sub(string parent, string text) => _editor.AddSubtask(_list, parent, text);
}
