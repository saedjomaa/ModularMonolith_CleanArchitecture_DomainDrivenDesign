using CourseHub.BuildingBlocks.Domain;
using CourseHub.BuildingBlocks.Presentation.Results;

namespace CourseHub.BuildingBlocks.Presentation.Endpoints;

/// <summary>
/// Endpoint metadata listing the errors an endpoint can return. The API's OpenAPI
/// configuration turns it into response descriptions (code + description per status).
/// </summary>
public sealed record ErrorCodesMetadata(IReadOnlyList<Error> Errors);
