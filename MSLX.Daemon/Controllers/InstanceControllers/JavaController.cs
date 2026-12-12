using Microsoft.AspNetCore.Mvc;
using MKC.Daemon.Services;
using MKC.SDK.IServices;
using MKC.SDK.Models;
using Newtonsoft.Json.Linq;

namespace MKC.Daemon.Controllers.InstanceControllers;

[Route("api/java")]
[ApiController]
public class JavaController : ControllerBase
{
    private readonly IJavaScannerService _javaScanner;

    public JavaController(IJavaScannerService javaScanner)
    {
        _javaScanner = javaScanner;
    }

    [HttpGet("list")]
    public async Task<IActionResult> GetJavaList([FromQuery] bool refresh = false)
    {
        var javaList = await _javaScanner.ScanJavaAsync(refresh);
        return Ok(new ApiResponse<object>
        {
            Code = 200,
            Message = refresh ? "刷新成功" : "获取成功",
            Data = javaList
        });
    }
}