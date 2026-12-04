namespace CourseHub.BuildingBlocks.Application.Auth;

/// <summary>Role names (USR-03). Shared so every module can authorize by them.</summary>
public static class Roles
{
    public const string Student = "Student";

    public const string Instructor = "Instructor";
}

/// <summary>Authorization policy names. The policies are registered by the Users module.</summary>
public static class Policies
{
    public const string StudentOnly = "StudentOnly";

    public const string InstructorOnly = "InstructorOnly";
}
