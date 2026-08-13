using System.Net;
using System.Net.Http.Json;
using Estoque.Api.Contracts;

namespace Estoque.Api.Tests;

/// <summary>
/// Testes da simulação de falha. Garantem que ela derruba os endpoints de negócio e,
/// principalmente, que os endpoints de diagnóstico continuam respondendo — do contrário
/// seria impossível desligar a simulação depois de ligá-la.
/// </summary>
public class FalhaSimuladaTests(EstoqueApiFactory fabrica) : IClassFixture<EstoqueApiFactory>
{
    private readonly HttpClient _cliente = fabrica.CreateClient();

    [Fact(DisplayName = "Com a falha ligada os endpoints de negócio devolvem 503 e o diagnóstico continua acessível")]
    public async Task FalhaSimulada_DeveAfetarApenasEndpointsDeNegocio()
    {
        try
        {
            var ligar = await _cliente.PostAsJsonAsync(
                "/api/diagnostico/falha-simulada",
                new ChaosRequest(true, ModoFalhaDto.Erro, null));

            Assert.Equal(HttpStatusCode.OK, ligar.StatusCode);

            var listagem = await _cliente.GetAsync("/api/produtos");
            Assert.Equal(HttpStatusCode.ServiceUnavailable, listagem.StatusCode);
            Assert.Equal("ESTOQUE_INDISPONIVEL", await TestHelpers.LerCodigoDoErroAsync(listagem));

            var saude = await _cliente.GetAsync("/health");
            Assert.Equal(HttpStatusCode.ServiceUnavailable, saude.StatusCode);

            // O caminho de volta precisa continuar aberto.
            var estado = await _cliente.GetFromJsonAsync<ChaosDto>(
                "/api/diagnostico/falha-simulada",
                TestHelpers.Json);
            Assert.NotNull(estado);
            Assert.True(estado.Habilitado);
        }
        finally
        {
            await _cliente.PostAsJsonAsync(
                "/api/diagnostico/falha-simulada",
                new ChaosRequest(false, ModoFalhaDto.Erro, null));
        }

        var apos = await _cliente.GetAsync("/api/produtos");
        Assert.Equal(HttpStatusCode.OK, apos.StatusCode);
    }
}
