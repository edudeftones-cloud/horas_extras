namespace He.App.Identity;

/// Usuário autenticado (claims do cookie de autenticação).
/// Implementação concreta a partir de ClaimsPrincipal — Task 9.
public interface ICurrentUser
{
    string Sam { get; }
    string Sid { get; }
    string DisplayName { get; }
}
