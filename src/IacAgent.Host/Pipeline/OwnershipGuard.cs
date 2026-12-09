using IacAgent.Core;
using IacAgent.Host.Terraform;

namespace IacAgent.Host.Pipeline;

/// <summary>
/// Keeps a run accountable for what it wrote and only for that.
/// </summary>
/// <remarks>
/// Three rules, all derived from the frozen snapshot rather than from reading the user's intent,
/// which is the only way they can be reliable:
/// <list type="number">
/// <item>A finding in a file the run did not create is reported, never repaired. Rewriting someone
/// else's <c>vpc.tf</c> to clear a finding that predates the run is not a fix.</item>
/// <item>A file that existed before, and holds nothing the request named, is not written at all.</item>
/// <item>No address that existed before may disappear. This is the destructive case, and an address
/// is checkable where an attribute is not — <c>terraform plan</c> is the answer to the rest.</item>
/// </list>
/// </remarks>
internal static class OwnershipGuard
{
    /// <summary>Gate results after unowned findings have been set aside, and the findings themselves.</summary>
    /// <param name="Results">
    /// What the run is accountable for. A gate whose only failures were in files the run did not
    /// create passes here, because the loop must not spend its iterations on code it may not touch.
    /// </param>
    /// <param name="SetAside">
    /// The findings that were reclassified. They are real and have to be reported, or a passing run
    /// would imply the whole project is clean when only the part this run wrote is.
    /// </param>
    internal sealed record Scoped(IReadOnlyList<GateResult> Results, IReadOnlyList<GateIssue> SetAside);

    /// <summary>Reclassifies findings that point at files the run did not create.</summary>
    public static Scoped Rescope(IReadOnlyList<GateResult> results, ExistingConfiguration existing)
    {
        ArgumentNullException.ThrowIfNull(results);
        ArgumentNullException.ThrowIfNull(existing);
        if (existing.IsEmpty)
        {
            return new Scoped(results, []);
        }

        var scoped = new List<GateResult>(results.Count);
        var setAside = new List<GateIssue>();
        foreach (var result in results)
        {
            var kept = new List<GateIssue>();
            foreach (var issue in result.Issues)
            {
                if (issue.IsBlocking && !Owns(existing, issue.File))
                {
                    setAside.Add(issue);
                    kept.Add(issue with { IsBlocking = false });
                }
                else
                {
                    kept.Add(issue);
                }
            }

            scoped.Add(new GateResult(result.GateName, !kept.Exists(issue => issue.IsBlocking), kept));
        }

        return new Scoped(scoped, setAside);
    }

    /// <summary>
    /// Drops writes to files that existed before and hold nothing the request named, and says which.
    /// A file holding a named resource stays writable: "make the uploads bucket private" is a change
    /// to the file that declares it, and refusing would make editing impossible.
    /// </summary>
    public static (IReadOnlyList<GeneratedFile> Allowed, IReadOnlyList<string> Refused) Filter(
        IReadOnlyList<GeneratedFile> files,
        ExistingConfiguration existing,
        string workspace)
    {
        ArgumentNullException.ThrowIfNull(files);
        ArgumentNullException.ThrowIfNull(existing);
        if (existing.IsEmpty)
        {
            return (files, []);
        }

        var allowed = new List<GeneratedFile>();
        var refused = new List<string>();
        foreach (var file in files)
        {
            if (existing.Owns(file.RelativePath) || NamesSomethingIn(existing, workspace, file.RelativePath))
            {
                allowed.Add(file);
            }
            else
            {
                refused.Add(file.RelativePath);
            }
        }

        return (allowed, refused);
    }

    /// <summary>
    /// Addresses that existed before and are no longer declared anywhere in the workspace.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Checked after every write rather than trusted to a prompt rule. An address that existed and
    /// now does not is a destroy, and decision 6 says that never happens without being asked.
    /// </para>
    /// <para>
    /// Local state is consulted as well as the snapshot, and it is the stronger of the two: the
    /// snapshot says what the configuration declared, while state says what actually exists. A
    /// resource somebody applied and later deleted from their <c>.tf</c> files is in state and not in
    /// the snapshot, and dropping it is still a destroy. Remote state is unreachable from here, so
    /// this is the best available answer rather than a complete one.
    /// </para>
    /// </remarks>
    public static IReadOnlyList<string> Removed(string workspace, ExistingConfiguration existing)
    {
        ArgumentNullException.ThrowIfNull(workspace);
        ArgumentNullException.ThrowIfNull(existing);
        var existed = existing.Resources
            .Concat(StateInventory.Read(workspace))
            .Distinct(StringComparer.Ordinal)
            .ToList();
        if (existed.Count == 0)
        {
            return [];
        }

        var declared = ConfigurationReader.Read(workspace)?.Addresses ?? [];
        var present = declared.ToHashSet(StringComparer.Ordinal);
        return existed.Where(address => !present.Contains(address)).ToList();
    }

    /// <summary>
    /// Adds the ownership failures no gate can see: a write that was refused, and anything that
    /// existed before and no longer does.
    /// </summary>
    public static IReadOnlyList<GateResult> WithOwnershipFailures(
        IReadOnlyList<GateResult> results,
        ExistingConfiguration existing,
        string workspace,
        IReadOnlyList<string> refused,
        PlanOutcome plan)
    {
        ArgumentNullException.ThrowIfNull(results);
        ArgumentNullException.ThrowIfNull(existing);
        ArgumentNullException.ThrowIfNull(refused);
        ArgumentNullException.ThrowIfNull(plan);
        if (existing.IsEmpty && !plan.Destroys)
        {
            return results;
        }

        var added = new List<GateResult>(results);

        // The plan is the better answer where it could run, because it sees a replacement that a
        // comparison of declared addresses cannot. The comparison still runs: it needs no provider
        // and it covers the configurations where a plan is unavailable.
        var destruction = PlanIssue(plan) ?? RemovalIssue(Removed(workspace, existing));
        if (destruction is not null)
        {
            added.Add(destruction);
        }

        if (refused.Count > 0)
        {
            added.Add(new GateResult(
                KnownGates.Developer,
                false,
                [
                    new GateIssue(
                        string.Empty,
                        null,
                        "not-yours-to-write",
                        "error",
                        $"These files were here before this run and the request named nothing in them, so they were not written: {string.Join(", ", refused)}. Put your changes in a new file."),
                ]));
        }

        return added;
    }

    /// <summary>Turns removals into a blocking issue the developer can act on.</summary>
    public static GateResult? RemovalIssue(IReadOnlyList<string> removed)
    {
        ArgumentNullException.ThrowIfNull(removed);
        if (removed.Count == 0)
        {
            return null;
        }

        var message =
            $"These existed before this run and are no longer declared: {string.Join(", ", removed)}. "
            + "Put them back exactly as they were. Removing something you were not asked about destroys real infrastructure.";
        return new GateResult(
            KnownGates.Developer,
            false,
            [new GateIssue(string.Empty, null, "removed-existing-resource", "error", message)]);
    }

    /// <summary>
    /// Turns what a plan says into a blocking issue.
    /// </summary>
    /// <remarks>
    /// A <c>delete</c> or <c>replace</c> in a plan concerns something that is in state, which is to
    /// say something that was really applied. Naming a resource authorises changing it, never
    /// destroying it, so this blocks regardless: the developer is told to find a change that keeps
    /// the resource, and a person decides if there is not one.
    /// </remarks>
    public static GateResult? PlanIssue(PlanOutcome plan)
    {
        ArgumentNullException.ThrowIfNull(plan);
        if (!plan.Destroys)
        {
            return null;
        }

        var parts = new List<string>();
        if (plan.Destroyed.Count > 0)
        {
            parts.Add($"destroy {string.Join(", ", plan.Destroyed)}");
        }

        if (plan.Replaced.Count > 0)
        {
            parts.Add($"replace {string.Join(", ", plan.Replaced)}, which destroys and recreates it");
        }

        var message =
            $"Terraform says this configuration would {string.Join(" and ", parts)}. "
            + "Those resources already exist. Find a change that keeps them as they are.";
        return new GateResult(
            KnownGates.Developer,
            false,
            [new GateIssue(string.Empty, null, "would-destroy-existing-resource", "error", message)]);
    }

    private static bool Owns(ExistingConfiguration existing, string file)
    {
        return string.IsNullOrWhiteSpace(file) || existing.Owns(Path.GetFileName(file));
    }

    private static bool NamesSomethingIn(ExistingConfiguration existing, string workspace, string relativePath)
    {
        if (existing.Named.Count == 0)
        {
            return false;
        }

        try
        {
            var path = Path.Combine(workspace, relativePath);
            if (!File.Exists(path))
            {
                return false;
            }

            var declared = HclReader.Read(File.ReadAllText(path)).Select(block => block.Type + "." + block.Name);
            return declared.Any(address => existing.Named.Contains(address, StringComparer.Ordinal));
        }
        catch (IOException)
        {
            return false;
        }
    }
}
