using CourseHub.BuildingBlocks.Application.Messaging;
using CourseHub.BuildingBlocks.Domain;
using CourseHub.Modules.Users.Application.Users.Profiles;
using CourseHub.Modules.Users.Domain.Users;
using CourseHub.Modules.Users.Infrastructure.Persistence;
using Microsoft.EntityFrameworkCore;

namespace CourseHub.Modules.Users.Infrastructure.Queries;

/// <summary>Read side (CQRS): no repository, no domain methods; read the data and project it to a DTO.</summary>
internal sealed class GetMyProfileQueryHandler(UsersDbContext db) : IQueryHandler<GetMyProfileQuery, UserProfileDto>
{
    public async Task<Result<UserProfileDto>> HandleAsync(GetMyProfileQuery query, CancellationToken cancellationToken)
    {
        var id = new UserId(query.UserId);
        var profile = await db.UserProfiles.AsNoTracking().FirstOrDefaultAsync(p => p.Id == id, cancellationToken);
        if (profile is null)
        {
            return UserErrors.NotFound;
        }

        var roles = await (
                from userRole in db.UserRoles
                join role in db.Roles on userRole.RoleId equals role.Id
                where userRole.UserId == query.UserId
                select role.Name!)
            .ToListAsync(cancellationToken);

        return new UserProfileDto(
            profile.Id.Value, profile.Email.Value, profile.FullName.Value, profile.PhoneNumber.Value, profile.RegisteredAt, roles);
    }
}
