using MediatR;
using Microsoft.AspNetCore.Mvc;

namespace QueryX.Samples.WebApi;

[ApiController]
[Route("cards")]
public sealed class CardsController(ISender sender) : ControllerBase
{
    [HttpGet]
    public async Task<ActionResult<CardPage>> List([FromQuery] QueryRequest query, CancellationToken cancellationToken)
    {
        const int defaultPageSize = 25;
        const int maximumPageSize = 100;
        try
        {
            if (query.Take > maximumPageSize)
                throw new QueryInputException($"Take cannot exceed {maximumPageSize}.");
            query.Take ??= defaultPageSize;
            return await sender.Send(new ListCards(query), cancellationToken);
        }
        catch (QueryInputException error)
        {
            return Problem(statusCode: StatusCodes.Status400BadRequest, title: "Invalid card query", detail: error.Message);
        }
    }
}