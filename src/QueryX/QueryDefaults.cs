namespace QueryX;

public static class QueryDefaults
{
    public static void Register<TEntity>(QueryProfile<TEntity> profile)
    {
        if (profile is null)
            throw new ArgumentNullException(nameof(profile));

        lock (State<TEntity>.Gate)
        {
            EnsureConfigurable<TEntity>();
            if (State<TEntity>.Profile is not null)
                throw new InvalidOperationException($"A default query profile is already registered for '{typeof(TEntity)}'.");
            State<TEntity>.Profile = profile;
        }
    }

    public static void EnableConventions<TEntity>()
    {
        lock (State<TEntity>.Gate)
        {
            EnsureConfigurable<TEntity>();
            State<TEntity>.ConventionsEnabled = true;
        }
    }

    internal static QueryProfile<TEntity> Resolve<TEntity>()
    {
        lock (State<TEntity>.Gate)
        {
            State<TEntity>.Resolved = true;
            if (State<TEntity>.ConventionsEnabled)
                State<TEntity>.Profile ??= QueryProfile<TEntity>.CreateConventionProfile();
            return State<TEntity>.Profile ?? throw new QueryInputException($"No query profile is configured for '{typeof(TEntity)}'.");
        }
    }

    private static void EnsureConfigurable<TEntity>()
    {
        if (State<TEntity>.Resolved)
            throw new InvalidOperationException($"Default query configuration for '{typeof(TEntity)}' has already been used.");
    }

    private static class State<TEntity>
    {
        internal static readonly object Gate = new();
        internal static QueryProfile<TEntity>? Profile;
        internal static bool ConventionsEnabled;
        internal static bool Resolved;
    }
}