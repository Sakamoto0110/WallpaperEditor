namespace WallpaperEditor.Core.Projects;

/// <summary>
/// The subtasks of a checklist. Entries stay a flat list, each with a level: the subtasks of an entry are the
/// entries right after it that sit deeper. A task with subtasks is done when all of them are.
/// </summary>
public static class ChecklistTree
{
    /// <summary>A task, a subtask and a sub-subtask.</summary>
    public const int Levels = 3;

    /// <summary>
    /// The levels as a tree can have them: from 0, at most one deeper than the entry above, and never past the last.
    /// Only a file edited by hand needs this.
    /// </summary>
    public static IReadOnlyList<ChecklistEntry> Normalize(IReadOnlyList<ChecklistEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);

        var result = new ChecklistEntry[entries.Count];
        var deepest = 0;
        for (var i = 0; i < entries.Count; i++)
        {
            var level = Math.Clamp(entries[i].Level, 0, deepest);
            result[i] = level == entries[i].Level ? entries[i] : entries[i] with { Level = level };
            deepest = Math.Min(level + 1, Levels - 1);
        }

        return result;
    }

    /// <summary>The index right after an entry and all of its subtasks.</summary>
    public static int SubtreeEnd(IReadOnlyList<ChecklistEntry> entries, int index)
    {
        ArgumentNullException.ThrowIfNull(entries);

        var end = index + 1;
        while (end < entries.Count && entries[end].Level > entries[index].Level)
        {
            end++;
        }

        return end;
    }

    /// <summary>The subtasks directly under an entry, or the top level tasks for an index of -1.</summary>
    public static (int Done, int Total) Count(IReadOnlyList<ChecklistEntry> entries, int index)
    {
        ArgumentNullException.ThrowIfNull(entries);

        var level = index < 0 ? 0 : entries[index].Level + 1;
        var end = index < 0 ? entries.Count : SubtreeEnd(entries, index);
        var (done, total) = (0, 0);
        for (var i = index + 1; i < end; i++)
        {
            if (entries[i].Level == level)
            {
                total++;
                done += entries[i].Done ? 1 : 0;
            }
        }

        return (done, total);
    }

    /// <summary>Some of the work under an entry is done, but not all of it.</summary>
    public static bool IsPartial(IReadOnlyList<ChecklistEntry> entries, int index)
    {
        ArgumentNullException.ThrowIfNull(entries);

        if (entries[index].Done)
        {
            return false;
        }

        var end = SubtreeEnd(entries, index);
        for (var i = index + 1; i < end; i++)
        {
            if (entries[i].Done)
            {
                return true;
            }
        }

        return false;
    }

    /// <summary>A task moves under the one above it, which needs one to move under, and room below the last level.</summary>
    public static bool CanIndent(IReadOnlyList<ChecklistEntry> entries, int index)
    {
        ArgumentNullException.ThrowIfNull(entries);

        if (index <= 0 || entries[index - 1].Level < entries[index].Level)
        {
            return false;
        }

        var end = SubtreeEnd(entries, index);
        for (var i = index; i < end; i++)
        {
            if (entries[i].Level + 1 >= Levels)
            {
                return false;
            }
        }

        return true;
    }

    public static bool CanOutdent(IReadOnlyList<ChecklistEntry> entries, int index)
    {
        ArgumentNullException.ThrowIfNull(entries);
        return entries[index].Level > 0;
    }

    public static bool CanAddSubtask(IReadOnlyList<ChecklistEntry> entries, int index)
    {
        ArgumentNullException.ThrowIfNull(entries);
        return entries[index].Level + 1 < Levels;
    }

    /// <summary>Marks each task that has subtasks by them: done only when every one is.</summary>
    public static IReadOnlyList<ChecklistEntry> RollUp(IReadOnlyList<ChecklistEntry> entries)
    {
        ArgumentNullException.ThrowIfNull(entries);

        var result = entries.ToArray();

        // From the bottom up, so subtasks are settled before the task above them.
        for (var i = result.Length - 1; i >= 0; i--)
        {
            var (done, total) = Count(result, i);
            if (total > 0 && result[i].Done != (done == total))
            {
                result[i] = result[i] with { Done = done == total };
            }
        }

        return result;
    }
}
