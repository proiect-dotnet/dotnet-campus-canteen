namespace dotnet_campus_canteen.Infrastructure.Authentication;

public class KeycloakOptions
{
  public const string SectionName = "Keycloak";

  /// <summary>
  /// The Keycloak realm authority, e.g. http://localhost:8080/realms/campus-canteen.
  /// Also used as the expected token issuer.
  /// </summary>
  public string Authority { get; set; } = string.Empty;

  /// <summary>
  /// The expected token audience (the OIDC client id), e.g. campus-canteen-api.
  /// </summary>
  public string Audience { get; set; } = string.Empty;

  /// <summary>
  /// Whether HTTPS is required when fetching OIDC metadata.
  /// Must be true in production; false is only acceptable for local development.
  /// </summary>
  public bool RequireHttpsMetadata { get; set; } = true;
}
