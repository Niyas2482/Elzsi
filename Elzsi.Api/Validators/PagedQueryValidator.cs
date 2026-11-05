using Elzsi.Api.DTOs.Clients;
using Elzsi.Api.DTOs.Common;
using Elzsi.Api.DTOs.Projects;
using Elzsi.Api.DTOs.Users;
using FluentValidation;

namespace Elzsi.Api.Validators;

public abstract class PagedQueryValidator<T> : AbstractValidator<T> where T : PagedQuery
{
    protected PagedQueryValidator()
    {
        RuleFor(x => x.Page).GreaterThanOrEqualTo(1).WithMessage("Page must be 1 or more.");
        RuleFor(x => x.PageSize).InclusiveBetween(1, 100).WithMessage("Page size must be between 1 and 100.");
        RuleFor(x => x.Search).MaximumLength(100).WithMessage("Search text is too long.");
        RuleFor(x => x.SortBy).MaximumLength(30);
        RuleFor(x => x.SortDir)
            .Must(d => d == null || d.Equals("asc", StringComparison.OrdinalIgnoreCase) || d.Equals("desc", StringComparison.OrdinalIgnoreCase))
            .WithMessage("Sort direction must be 'asc' or 'desc'.");
    }
}

public class ClientListQueryValidator : PagedQueryValidator<ClientListQuery> { }
public class ProjectListQueryValidator : PagedQueryValidator<ProjectListQuery> { }
public class UserListQueryValidator : PagedQueryValidator<UserListQuery> { }