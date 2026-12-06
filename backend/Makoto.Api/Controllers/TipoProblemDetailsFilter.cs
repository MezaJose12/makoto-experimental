using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace Makoto.Api.Controllers;

/// <summary>
/// T2-35 (06/12): los controladores llevan [Produces("application/json")], y ese atributo también cambiaba
/// el tipo de los errores (ProblemDetails, incluidos los 400 automáticos de validación) a «application/json».
/// Este filtro corre después (Order alto) y devuelve el tipo estándar «application/problem+json».
/// Lo comprueba ApiTests.ErroresDeValidacion_SalenComoProblemDetails.
/// </summary>
public sealed class TipoProblemDetailsFilter : IResultFilter, IOrderedFilter
{
    public int Order => int.MaxValue;

    public void OnResultExecuting(ResultExecutingContext context)
    {
        if (context.Result is ObjectResult { Value: ProblemDetails } resultado)
        {
            resultado.ContentTypes.Clear();
            resultado.ContentTypes.Add("application/problem+json");
        }
    }

    public void OnResultExecuted(ResultExecutedContext context) { }
}
