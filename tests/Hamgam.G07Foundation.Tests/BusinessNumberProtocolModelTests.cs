using Hamgam.Foundation.Contracts;
using Hamgam.Sales.Domain;
using Hamgam.Sales.Persistence;
using Xunit;

// MODEL CHECK ONLY: deterministic sequential interleavings, not SQL, concurrency or production code.
public sealed class BusinessNumberProtocolModelTests
{
    private readonly record struct Scope(string Company, string ObjectType);
    private sealed record Entry(Scope Scope, byte[] Number, bool Closed = false);
    private enum Outcome { Inserted, Duplicate, Wait, LockFailure, CapacityFailure, Unknown }
    private sealed class Model
    {
        private readonly Dictionary<string, string> locks = new(StringComparer.Ordinal);
        private readonly List<Entry> committed = [];
        private readonly Func<Scope, string> lockKey;
        private readonly int maxBytes;
        public Model(Func<Scope, string>? lockKey = null, int maxBytes = int.MaxValue) { this.lockKey = lockKey ?? (s => $"{s.Company.Length}:{s.Company}{s.ObjectType.Length}:{s.ObjectType}"); this.maxBytes = maxBytes; }
        public int Count(Scope scope) => committed.Count(x => x.Scope == scope);
        public IReadOnlyList<Entry> Snapshot() => committed.Select(x => x with { Number = (byte[])x.Number.Clone() }).ToArray();
        private static byte[] Bytes(string value)
        {
            var order = new CustomerOrder(new("id"), new("company"), new("relationship"), new CustomerOrderBusinessNumber(value));
            return new CustomerOrderRow(order).Number;
        }
        private static bool Exists(IEnumerable<Entry> entries, Scope scope, byte[] bytes) => entries.Any(x => x.Scope == scope && x.Number.AsSpan().SequenceEqual(bytes));
        public bool Has(Scope scope, string value) => Exists(committed, scope, Bytes(value));
        public bool SnapshotHas(IReadOnlyList<Entry> snapshot, Scope scope, string value) => Exists(snapshot, scope, Bytes(value));
        public Outcome Acquire(string writer, Scope scope, bool fail = false)
        {
            if (fail) return Outcome.LockFailure;
            var key = lockKey(scope);
            if (locks.TryGetValue(key, out var owner) && owner != writer) return Outcome.Wait;
            locks[key] = writer; return Outcome.Inserted;
        }
        public Outcome Commit(string writer, Scope scope, string value, bool loseResponse = false)
        {
            var key = lockKey(scope);
            if (!locks.TryGetValue(key, out var owner) || owner != writer) throw new InvalidOperationException("model requires lock");
            var bytes = Bytes(value);
            Outcome result;
            if (bytes.Length > maxBytes) result = Outcome.CapacityFailure;
            else if (Exists(committed, scope, bytes)) result = Outcome.Duplicate;
            else { committed.Add(new(scope, bytes)); result = loseResponse ? Outcome.Unknown : Outcome.Inserted; }
            locks.Remove(key); return result;
        }
        public void Rollback(string writer, Scope scope)
        {
            var key = lockKey(scope);
            if (locks.TryGetValue(key, out var owner) && owner == writer) locks.Remove(key);
        }
        public void Close(Scope scope) { var index = committed.FindIndex(x => x.Scope == scope); committed[index] = committed[index] with { Closed = true }; }
        public void UnsafeDelete(Scope scope) => committed.RemoveAll(x => x.Scope == scope);
        public void Bypass(Scope scope, string value) => committed.Add(new(scope, Bytes(value)));
        public void UnsafeCommitFromSnapshot(Scope scope, string value, IReadOnlyList<Entry> snapshot)
        {
            var bytes = Bytes(value); if (!Exists(snapshot, scope, bytes)) committed.Add(new(scope, bytes));
        }
    }
    private static readonly Scope A = new("A", "CustomerOrder"), B = new("B", "CustomerOrder"), Other = new("A", "OtherType");

    [Fact] public void Snapshot_bytes_are_isolated_and_later_commits_do_not_change_snapshot()
    {
        var m = new Model(); m.Acquire("one", A); m.Commit("one", A, "number"); m.Close(A);
        var snapshot = m.Snapshot(); var captured = Assert.Single(snapshot);
        Assert.Equal(A, captured.Scope); Assert.True(captured.Closed);
        captured.Number[^1] ^= 1;
        Assert.True(m.Has(A, "number"));
        m.Acquire("two", A); Assert.Equal(Outcome.Duplicate, m.Commit("two", A, "number"));
        m.Acquire("three", A); Assert.Equal(Outcome.Inserted, m.Commit("three", A, "number2"));
        Assert.False(m.SnapshotHas(snapshot, A, "number2")); Assert.Single(snapshot); Assert.Equal(2, m.Count(A));
    }
    [Fact] public void Same_number_waits_then_fresh_check_rejects_duplicate()
    {
        var m = new Model(); Assert.Equal(Outcome.Inserted, m.Acquire("one", A)); Assert.Equal(Outcome.Wait, m.Acquire("two", A));
        Assert.Equal(Outcome.Inserted, m.Commit("one", A, "n")); Assert.Equal(Outcome.Inserted, m.Acquire("two", A));
        Assert.Equal(Outcome.Duplicate, m.Commit("two", A, "n")); Assert.Equal(1, m.Count(A));
    }
    [Fact] public void Different_numbers_serialize_in_same_scope_but_both_survive()
    {
        var m = new Model(); m.Acquire("one", A); Assert.Equal(Outcome.Wait, m.Acquire("two", A));
        Assert.Equal(Outcome.Inserted, m.Commit("one", A, "n1")); m.Acquire("two", A);
        Assert.Equal(Outcome.Inserted, m.Commit("two", A, "n2")); Assert.Equal(2, m.Count(A));
    }
    [Fact] public void Distinct_companies_and_object_types_are_independent_scopes()
    {
        var m = new Model(); Assert.Equal(Outcome.Inserted, m.Acquire("one", A)); Assert.Equal(Outcome.Inserted, m.Acquire("two", B)); Assert.Equal(Outcome.Inserted, m.Acquire("three", Other));
        Assert.Equal(Outcome.Inserted, m.Commit("one", A, "n")); Assert.Equal(Outcome.Inserted, m.Commit("two", B, "n")); Assert.Equal(Outcome.Inserted, m.Commit("three", Other, "n"));
        Assert.Equal(1, m.Count(A)); Assert.Equal(1, m.Count(B)); Assert.Equal(1, m.Count(Other));
    }
    [Fact] public void Failed_lock_and_rollback_do_not_reserve_or_insert()
    {
        var m = new Model(); Assert.Equal(Outcome.LockFailure, m.Acquire("one", A, fail: true));
        Assert.Throws<InvalidOperationException>(() => m.Commit("one", A, "n")); Assert.Equal(0, m.Count(A));
        m.Acquire("one", A); m.Rollback("one", A); Assert.Equal(Outcome.Inserted, m.Acquire("two", A));
        Assert.Equal(Outcome.Inserted, m.Commit("two", A, "n")); Assert.Equal(1, m.Count(A));
    }
    [Fact] public void Prelock_snapshot_can_miss_committed_value_and_cause_duplicate()
    {
        var m = new Model(); var stale = m.Snapshot(); m.Acquire("one", A); m.Commit("one", A, "n");
        m.Acquire("two", A); Assert.False(m.SnapshotHas(stale, A, "n"));
        m.UnsafeCommitFromSnapshot(A, "n", stale); m.Rollback("two", A); Assert.Equal(2, m.Count(A));
    }
    [Fact] public void Lost_commit_response_remains_unknown_even_when_record_exists()
    {
        var m = new Model(); m.Acquire("one", A); Assert.Equal(Outcome.Unknown, m.Commit("one", A, "n", loseResponse: true));
        Assert.True(m.Has(A, "n")); m.Acquire("retry", A); Assert.Equal(Outcome.Duplicate, m.Commit("retry", A, "n"));
        // A duplicate on retry cannot identify which request committed without a recovery contract.
    }
    [Fact] public void Bypass_writer_breaks_uniqueness_despite_cooperating_lock()
    {
        var m = new Model(); m.Acquire("one", A); m.Bypass(A, "n"); m.Bypass(A, "n");
        Assert.Equal(2, m.Count(A)); Assert.Equal(Outcome.Duplicate, m.Commit("one", A, "n"));
    }
    [Fact] public void Closure_preserves_number_but_unsafe_delete_permits_reuse()
    {
        var m = new Model(); m.Acquire("one", A); m.Commit("one", A, "n"); m.Close(A);
        m.Acquire("two", A); Assert.Equal(Outcome.Duplicate, m.Commit("two", A, "n"));
        m.UnsafeDelete(A); m.Acquire("three", A); Assert.Equal(Outcome.Inserted, m.Commit("three", A, "n"));
    }
    [Fact] public void Colliding_lock_names_add_contention_not_value_equality()
    {
        var m = new Model(_ => "forced-collision"); m.Acquire("one", A); Assert.Equal(Outcome.Wait, m.Acquire("two", B));
        Assert.Equal(Outcome.Inserted, m.Commit("one", A, "first")); m.Acquire("two", B);
        Assert.Equal(Outcome.Inserted, m.Commit("two", B, "second")); Assert.True(m.Has(A, "first")); Assert.True(m.Has(B, "second"));
    }
    [Fact] public void Model_capacity_rejection_is_explicit_and_does_not_define_a_business_limit()
    {
        var m = new Model(maxBytes: 8); m.Acquire("one", A);
        Assert.Equal(Outcome.CapacityFailure, m.Commit("one", A, new string('x', 2000))); Assert.Equal(0, m.Count(A));
    }
    [Fact] public void Candidate_exact_bytes_distinguish_case_whitespace_unicode_and_nulls()
    {
        var m = new Model(); var values = new[] { "a", "A", "a ", "a\0", "\u00e9", "e\u0301", "\ud800", "\ud801" };
        foreach (var value in values) { m.Acquire("one", A); Assert.Equal(Outcome.Inserted, m.Commit("one", A, value)); }
        Assert.Equal(values.Length, m.Count(A)); foreach (var value in values) Assert.True(m.Has(A, value));
    }
}
