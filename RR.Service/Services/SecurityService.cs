namespace RR.Service.Services;

public class SecurityService(
    IOptions<JWTSettings> jWTConfiguration,
    IHttpContextAccessor httpContextAccessor,
    IUserRepository userRepository,
    IGroupRepository groupRepository
) : ISecurityService
{
    private readonly JWTSettings JWTSettings = jWTConfiguration.Value;
    private readonly SigningCredentials signingCredentials = new(new SymmetricSecurityKey(Encoding.UTF8.GetBytes(jWTConfiguration.Value.Key)), SecurityAlgorithms.HmacSha256);

    public async Task<UserGroupDBO?> EnsureCanRead(IOwnable ownable)
    {
        var userGroup = await GetUserGroup(ownable.GroupId);
        if (!userGroup?.CanRead ?? true)
            throw new UnauthorizedAccessException("You do not have permission to access others resources in this group.");
        return userGroup;
    }
    public async Task<UserGroupDBO?> EnsureCanReadOwn(IOwnable ownable)
    {
        var userGroup = await GetUserGroup(ownable.GroupId);
        if (!userGroup?.CanReadOwn ?? true)
            throw new UnauthorizedAccessException("You do not have permission to access your own resources in this group.");
        return userGroup;
    }
    public async Task<UserGroupDBO?> EnsureCanEdit(IOwnable ownable)
    {
        var userGroup = await GetUserGroup(ownable.GroupId);
        if (!userGroup?.CanEdit ?? true)
            throw new UnauthorizedAccessException("You do not have permissions to edit others resources in this group.");
        return userGroup;
    }
    public async Task<UserGroupDBO?> EnsureCanEditOwn(IOwnable ownable)
    {
        var userGroup = await GetUserGroup(ownable.GroupId);
        if (!userGroup?.CanEditOwn ?? true)
            throw new UnauthorizedAccessException("You do not have permissions to add or edit your resources in this group.");
        return userGroup;
    }

    public async Task<UserGroupDBO?> GetUserGroup(int? groupId)
    {
        var userEmail = httpContextAccessor.HttpContext!.GetUserEmail();
        return await groupRepository.GetUserGroup(userEmail, groupId);
    }

    public async Task<string> RegisterAsync(Login login)
    {
        var newUser = await userRepository.RegisterAsync(login);

        return await GetJwtTokenAsync(newUser);
    }

    public async Task<string> LoginAsync(Login user)
    {
        var userDBO = await userRepository.LoginAsync(user);

        return await GetJwtTokenAsync(userDBO);
    }

    async Task<string> GetJwtTokenAsync(UserDBO user)
    {
        List<Claim> claims =
        [
            new(JwtRegisteredClaimNames.Email, user.Email!),
            new(JwtRegisteredClaimNames.Sub, user.Id),
            new(JwtRegisteredClaimNames.Jti, Guid.NewGuid().ToString())
        ];
        claims.AddRange((await userRepository.GetRolesAsync(user)).Select(role => new Claim(ClaimTypes.Role, role)));

        var jwtSecurityToken = new JwtSecurityToken(
            issuer: JWTSettings.Issuer,
            audience: JWTSettings.Audience,
            claims: claims,
            notBefore: DateTime.UtcNow,
            expires: DateTime.UtcNow.AddDays(JWTSettings.SlidingExpirationInDays),
            signingCredentials: signingCredentials);

        return new JwtSecurityTokenHandler().WriteToken(jwtSecurityToken);
    }
    public async Task<string> RefreshTokenAsync()
    {
        var userDBO = await GetUserAsync();

        var newToken = await GetJwtTokenAsync(userDBO);

        return newToken;
    }

    public async Task<UserDBO> GetUserAsync()
    {
        var principal = httpContextAccessor.HttpContext?.User;
        var userId = principal?.Identity?.IsAuthenticated == true
            ? principal.FindFirstValue(ClaimTypes.NameIdentifier)
            : null;
        if (string.IsNullOrEmpty(userId))
            throw new UnauthorizedAccessException("Authentication is required.");
        return await userRepository.GetUserByIdAsync(userId);
    }
}
