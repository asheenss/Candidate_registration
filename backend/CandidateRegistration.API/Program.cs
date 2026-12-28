using System.Globalization;
using CandidateRegistration.API.Configuration;
using CandidateRegistration.API.Data;
using CandidateRegistration.API.Middleware;
using CandidateRegistration.API.Services;
using CandidateRegistration.API.Setup;
using CandidateRegistration.API.Validators;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.Extensions.Options;
using Microsoft.IdentityModel.Tokens;
using Microsoft.OpenApi;

if (args is [AdminPasswordCommand.Name])
{
    return AdminPasswordCommand.Run();
}

// Form values such as "8.5" must be read the same way whatever the server's regional settings are.
CultureInfo.DefaultThreadCurrentCulture = CultureInfo.InvariantCulture;
CultureInfo.CurrentCulture = CultureInfo.InvariantCulture;

var builder = WebApplication.CreateBuilder(args);
var services = builder.Services;
var configuration = builder.Configuration;

services.Configure<StorageOptions>(configuration.GetSection(StorageOptions.Section));
services.Configure<AdminOptions>(configuration.GetSection(AdminOptions.Section));
services.Configure<JwtOptions>(configuration.GetSection(JwtOptions.Section));
services.Configure<RateLimitOptions>(configuration.GetSection(RateLimitOptions.Section));

services.AddSingleton(TimeProvider.System);
services.AddHttpContextAccessor();
services.AddSingleton<ICandidateStore, CsvStorageService>();
services.AddSingleton<IActivityStore, ActivityCsvStore>();
services.AddSingleton<IActivityService, ActivityService>();
services.AddSingleton<IUploadStorage, UploadStorageService>();
services.AddSingleton<ICandidateValidator, CandidateValidator>();
services.AddSingleton<ICandidateService, CandidateService>();
services.AddSingleton<JwtSigningKey>();
services.AddSingleton<IAuthService, AuthService>();

services.AddProblemDetails();
services.AddPublicEndpointRateLimits();

// Leave room for the form fields on top of the files. The validator reports files that are slightly too large;
// this limit stops the much larger ones before they are read.
var storage = configuration.GetSection(StorageOptions.Section).Get<StorageOptions>() ?? new StorageOptions();
var maxRequestBytes = (storage.MaxResumeSizeMb + storage.MaxPhotoSizeMb + 1) * 1024L * 1024L;
builder.WebHost.ConfigureKestrel(kestrel => kestrel.Limits.MaxRequestBodySize = maxRequestBytes);
services.Configure<FormOptions>(form => form.MultipartBodyLengthLimit = maxRequestBytes);

services.AddControllers().ConfigureApiBehaviorOptions(api =>
{
    // Form binding reports an oversized upload as a validation error with a technical message, so replace it.
    var invalidModelResponse = api.InvalidModelStateResponseFactory;
    api.InvalidModelStateResponseFactory = context =>
        context.HttpContext.Request.ContentLength > maxRequestBytes
            ? throw new BadHttpRequestException("Request too large.", StatusCodes.Status413PayloadTooLarge)
            : invalidModelResponse(context);
});

services.AddAuthentication(JwtBearerDefaults.AuthenticationScheme).AddJwtBearer();
services.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
    .Configure<IOptions<JwtOptions>, JwtSigningKey>((bearer, jwt, signingKey) =>
    {
        bearer.MapInboundClaims = false;
        bearer.TokenValidationParameters = new TokenValidationParameters
        {
            ValidIssuer = jwt.Value.Issuer,
            ValidAudience = jwt.Value.Audience,
            IssuerSigningKey = signingKey.Key,
            ValidAlgorithms = [SecurityAlgorithms.HmacSha256],
            NameClaimType = "name",
            RoleClaimType = "role",
            ClockSkew = TimeSpan.FromSeconds(30),
        };
    });
services.AddAuthorization();

services.AddCors(cors => cors.AddDefaultPolicy(policy => policy
    .WithOrigins(configuration.GetSection("Cors:AllowedOrigins").Get<string[]>() ?? [])
    .WithMethods("GET", "POST", "PUT", "DELETE")
    .WithHeaders("Authorization", "Content-Type")
    .WithExposedHeaders("Content-Disposition", "Retry-After")));

services.AddSwaggerGen(swagger =>
{
    swagger.SwaggerDoc("v1", new OpenApiInfo { Title = "Candidate Registration API", Version = "v1" });
    swagger.IncludeXmlComments(typeof(Program).Assembly);
    swagger.AddSecurityDefinition("Bearer", new OpenApiSecurityScheme
    {
        Type = SecuritySchemeType.Http,
        Scheme = "bearer",
        BearerFormat = "JWT",
        Description = "Paste the accessToken returned by POST /api/auth/login.",
    });
    swagger.AddSecurityRequirement(document => new OpenApiSecurityRequirement
    {
        [new OpenApiSecuritySchemeReference("Bearer", document)] = [],
    });
});

var app = builder.Build();

app.UseMiddleware<ExceptionHandlingMiddleware>();
app.UseStatusCodePages();
app.Use((context, next) =>
{
    context.Response.Headers.XContentTypeOptions = "nosniff";
    return next(context);
});

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}
else
{
    app.UseHsts();
    app.UseHttpsRedirection();
}

app.UseRouting();
app.UseCors();
app.UseRateLimiter();
app.UseAuthentication();
app.UseAuthorization();
app.MapControllers();

if (!app.Services.GetRequiredService<IAuthService>().IsConfigured)
{
    app.Logger.LogWarning(
        "No administrator password is set, so nobody can sign in. Run: dotnet run -- {Command}", AdminPasswordCommand.Name);
}

if (app.Services.GetRequiredService<JwtSigningKey>().IsTemporary)
{
    app.Logger.LogInformation("Jwt:SigningKey is not set. Administrators must sign in again after each restart");
}

app.Run();
return 0;
