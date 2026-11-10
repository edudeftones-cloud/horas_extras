namespace He.App.Identity;

public enum ContaBuscaStatus
{
    Ok,
    CredencialRejeitada,
    Indisponivel,
}

/// Verifica se a conta de busca do AD (Auth:Ldap:SearchUser/SearchPassword) ainda autentica.
public interface IContaBuscaVerificador
{
    Task<ContaBuscaStatus> VerificarAsync(CancellationToken ct);
}
