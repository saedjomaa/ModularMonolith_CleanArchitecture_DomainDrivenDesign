using CourseHub.Api.ErrorHandling;
using CourseHub.Api.OpenApi;
using CourseHub.BuildingBlocks.Infrastructure;
using CourseHub.BuildingBlocks.Presentation.Endpoints;
using CourseHub.Modules.Billing.Infrastructure;
using CourseHub.Modules.Billing.Presentation;
using CourseHub.Modules.Courses.Infrastructure;
using CourseHub.Modules.Courses.Presentation;
using CourseHub.Modules.Enrollment.Infrastructure;
using CourseHub.Modules.Enrollment.Presentation;
using CourseHub.Modules.Notifications.Infrastructure;
using CourseHub.Modules.Notifications.Presentation;
using CourseHub.Modules.Users.Infrastructure;
using CourseHub.Modules.Users.Presentation;
using Scalar.AspNetCore;

/*
 The Bootstrapper is the COMPOSITION ROOT: the only project that knows every module.
 Each module exposes two entry points:
   - Add<X>Module      (Infrastructure): persistence, adapters, handlers, inbox/outbox
   - Add<X>Presentation / Map<X>Module (Presentation): validation and HTTP endpoints
*/

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddCourseHubOpenApi();
builder.Services.AddProblemDetails(options => options.CustomizeProblemDetails = ProblemDetailsCustomizer.Apply);
builder.Services.AddHealthChecks();
builder.Services.AddBuildingBlocks();

builder.Services
    .AddUsersModule(builder.Configuration).AddUsersPresentation()
    .AddCoursesModule(builder.Configuration).AddCoursesPresentation()
    .AddEnrollmentModule(builder.Configuration).AddEnrollmentPresentation()
    .AddBillingModule(builder.Configuration).AddBillingPresentation()
    .AddNotificationsModule(builder.Configuration).AddNotificationsPresentation();

var app = builder.Build();

app.UseExceptionHandler();
app.UseStatusCodePages();

if (app.Environment.IsDevelopment())
{
    app.MapOpenApi();
    app.MapScalarApiReference(options => options
        .WithTitle("CourseHub DDD API")
        .AddPreferredSecuritySchemes(OpenApiConfiguration.BearerSchemeName));
}

app.UseAuthentication();
app.UseAuthorization();

app.MapHealthChecks("/health");

// One root group so every module's endpoints get the standard responses (400/401/403/500) documented.
app.MapGroup(string.Empty)
   .WithStandardResponses()
   .MapUsersModule()
   .MapCoursesModule()
   .MapEnrollmentModule()
   .MapBillingModule()
   .MapNotificationsModule();

app.Run();

/// <summary>Exposed for tests (WebApplicationFactory, architecture tests).</summary>
public partial class Program;
