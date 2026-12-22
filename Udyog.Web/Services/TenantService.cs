namespace Udyog.Services;

public interface ITenantService
{
    int GetCurrentBusinessId();
}

public class TenantService : ITenantService
{
    private readonly IHttpContextAccessor _http;
    public TenantService(IHttpContextAccessor http) => _http = http;

    public int GetCurrentBusinessId()
    {
        var claim = _http.HttpContext?.User?.FindFirst("BusinessId")?.Value;
        return int.TryParse(claim, out int id) ? id : 0;
    }
}
