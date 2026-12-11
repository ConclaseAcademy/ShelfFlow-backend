//using Microsoft.AspNetCore.Authorization;
//using Microsoft.OpenApi;
////using Microsoft.OpenApi.Models;
//using Swashbuckle.AspNetCore.SwaggerGen;

//namespace ShelfFlow.API.Swagger;

//public sealed class AuthorizeOperationFilter : IOperationFilter
//{
//    public void Apply(
//        OpenApiOperation operation,
//        OperationFilterContext context)
//    {
//        var methodAttributes =
//            context.MethodInfo.GetCustomAttributes(true);

//        var controllerAttributes =
//            context.MethodInfo.DeclaringType?
//                .GetCustomAttributes(true)
//            ?? Array.Empty<object>();

//        var allAttributes = methodAttributes
//            .Concat(controllerAttributes)
//            .ToArray();

//        // Skip endpoints marked with AllowAnonymous.
//        if (allAttributes.OfType<IAllowAnonymous>().Any())
//            return;

//        // Only apply JWT security to Authorize endpoints.
//        if (!allAttributes.OfType<IAuthorizeData>().Any())
//            return;

//        operation.Security ??=
//            new List<OpenApiSecurityRequirement>();

//        operation.Security.Add(
//            new OpenApiSecurityRequirement
//            {
//                [
//                    new OpenApiSecurityScheme
//                    {
//                        Reference = new OpenApiReference
//                        {
//                            Type = ReferenceType.SecurityScheme,
//                            Id = "Bearer"
//                        }
//                    }
//                ] = Array.Empty<string>()
//            });
//    }
//}