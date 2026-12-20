using FluentValidation;
using MediatR;
using PulseWatch.Application.Abstractions;
using PulseWatch.Application.Common;

namespace PulseWatch.Application.Features.Auth;

public sealed record RegisterCommand(
    string WorkspaceName,
    string FullName,
    string Email,
    string Password) : IRequest<Result<AuthTokenResponse>>;

public sealed class RegisterCommandValidator : AbstractValidator<RegisterCommand>
{
    public RegisterCommandValidator()
    {
        RuleFor(x => x.WorkspaceName).NotEmpty().MinimumLength(2).MaximumLength(100);
        RuleFor(x => x.FullName).NotEmpty().MinimumLength(2).MaximumLength(100);
        RuleFor(x => x.Email).NotEmpty().EmailAddress().MaximumLength(256);
        RuleFor(x => x.Password)
            .NotEmpty()
            .MinimumLength(8)
            .Matches("[A-Z]").WithMessage("Password must contain at least one uppercase letter.")
            .Matches("[a-z]").WithMessage("Password must contain at least one lowercase letter.")
            .Matches("[0-9]").WithMessage("Password must contain at least one digit.");
    }
}

public sealed class RegisterCommandHandler : IRequestHandler<RegisterCommand, Result<AuthTokenResponse>>
{
    private readonly IIdentityService _identityService;

    public RegisterCommandHandler(IIdentityService identityService) => _identityService = identityService;

    public Task<Result<AuthTokenResponse>> Handle(RegisterCommand request, CancellationToken ct) =>
        _identityService.RegisterAgencyOwnerAsync(
            request.WorkspaceName,
            request.FullName,
            request.Email,
            request.Password,
            ct);
}

public sealed record LoginCommand(string Email, string Password) : IRequest<Result<AuthTokenResponse>>;

public sealed class LoginCommandValidator : AbstractValidator<LoginCommand>
{
    public LoginCommandValidator()
    {
        RuleFor(x => x.Email).NotEmpty().EmailAddress();
        RuleFor(x => x.Password).NotEmpty();
    }
}

public sealed class LoginCommandHandler : IRequestHandler<LoginCommand, Result<AuthTokenResponse>>
{
    private readonly IIdentityService _identityService;

    public LoginCommandHandler(IIdentityService identityService) => _identityService = identityService;

    public Task<Result<AuthTokenResponse>> Handle(LoginCommand request, CancellationToken ct) =>
        _identityService.LoginAsync(request.Email, request.Password, ct);
}

public sealed record RefreshTokenCommand(string RefreshToken) : IRequest<Result<AuthTokenResponse>>;

public sealed class RefreshTokenCommandValidator : AbstractValidator<RefreshTokenCommand>
{
    public RefreshTokenCommandValidator()
    {
        RuleFor(x => x.RefreshToken).NotEmpty();
    }
}

public sealed class RefreshTokenCommandHandler : IRequestHandler<RefreshTokenCommand, Result<AuthTokenResponse>>
{
    private readonly IIdentityService _identityService;

    public RefreshTokenCommandHandler(IIdentityService identityService) => _identityService = identityService;

    public Task<Result<AuthTokenResponse>> Handle(RefreshTokenCommand request, CancellationToken ct) =>
        _identityService.RefreshTokenAsync(request.RefreshToken, ct);
}
