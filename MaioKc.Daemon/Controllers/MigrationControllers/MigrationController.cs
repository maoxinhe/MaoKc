using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using MaioKc.Daemon.Services.Migration;
using MaioKc.Daemon.Utils;
using Newtonsoft.Json.Linq;

namespace MaioKc.Daemon.Controllers.MigrationControllers;

[ApiController]
[Route("api/migration")]
[Authorize(Roles = "admin")]
public class MigrationController : ControllerBase
{
    private readonly MigrationService _migration;

    public MigrationController(MigrationService migration)
    {
        _migration = migration;
    }

    /// <summary>预检旧面板数据目录/实例目录，返回逐条迁移报告（不写库）。</summary>
    [HttpPost("inspect")]
    public IActionResult Inspect([FromBody] JObject request)
    {
        var oldDataDir = request.Value<string>("oldDataDir");
        var oldInstanceDir = request.Value<string>("oldInstanceDir");

        var report = !string.IsNullOrWhiteSpace(oldInstanceDir)
            ? _migration.InspectDirectory(oldInstanceDir!)
            : _migration.InspectDirectory(oldDataDir!);

        return Ok(ApiResponseService.Success(report, "预检完成"));
    }

    /// <summary>按预检结果登记选中的旧实例。</summary>
    [HttpPost("import")]
    public IActionResult Import([FromBody] JObject request)
    {
        var results = _migration.Import(request);
        return Ok(ApiResponseService.Success(results, "迁移完成"));
    }
}
