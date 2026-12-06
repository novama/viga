namespace Viga.Hosting;

/// <summary>
///     The kind of an environment, whatever name it is given (<c>Prod</c> or <c>Production</c>, <c>QA2</c> or
///     <c>Testing</c>).
/// </summary>
/// <seealso cref="EnvironmentKindExtensions" />
public enum EnvironmentKind
{
    /// <summary>A name that is none of the known ones.</summary>
    Other = 0,

    /// <summary><c>Development</c> or <c>Dev</c>.</summary>
    Development,

    /// <summary><c>Testing</c>, or a name that starts with <c>QA</c> (<c>QA</c>, <c>QA2</c>).</summary>
    Testing,

    /// <summary><c>Staging</c> or <c>Stg</c>.</summary>
    Staging,

    /// <summary><c>UAT</c>, user acceptance testing.</summary>
    Acceptance,

    /// <summary><c>Production</c> or <c>Prod</c>.</summary>
    Production,
}
