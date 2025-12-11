using Microsoft.AspNetCore.Mvc;


[ApiExplorerSettings(IgnoreApi = false)]
[Route("ws-docs")]
public class WebSocketDocsController : ControllerBase
{
    /// <summary>
    /// WebSocket endpoint for live farm/pond updates.
    /// </summary>
    /// <remarks>
    /// Connect via `ws://fish-supply-chain.com/ws?access_token=JWT_HERE`.
    /// 
    /// - Requires a valid JWT access token.
    /// - Subscribes the connection to all farms and ponds owned by the user.
    /// - Messages are streamed over the socket.
    /// </remarks>
    [HttpGet]
    [ProducesResponseType(StatusCodes.Status101SwitchingProtocols)]
    [ProducesResponseType(StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(StatusCodes.Status400BadRequest)]
    public IActionResult Connect()
    {
        return StatusCode(StatusCodes.Status101SwitchingProtocols);
    }
}
