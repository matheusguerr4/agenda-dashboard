namespace AgendaApi.Aniversariantes;

public interface IAniversarianteRepository
{
    Task<IReadOnlyList<AniversarianteRow>> BuscarDoDiaAsync(
        DateOnly hoje,
        IReadOnlyList<ParMesDia> pares,
        CancellationToken ct = default);
}
