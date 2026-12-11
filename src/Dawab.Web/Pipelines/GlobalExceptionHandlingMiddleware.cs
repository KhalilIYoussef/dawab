using System.Net;
using System.Text.Json;
using Microsoft.AspNetCore.Mvc;

namespace Dawab.Web.Pipelines;

public class GlobalExceptionHandlingMiddleware
{
    private readonly RequestDelegate _next;
    private readonly ILogger<GlobalExceptionHandlingMiddleware> _logger;

    public GlobalExceptionHandlingMiddleware(RequestDelegate next, ILogger<GlobalExceptionHandlingMiddleware> logger)
    {
        _next = next;
        _logger = logger;
    }

    public async Task InvokeAsync(HttpContext context)
    {
        try
        {
            await _next(context);
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "حدث خطأ غير متوقع أثناء معالجة الطلب {RequestId}: {Message}", context.TraceIdentifier, ex.Message);
            await HandleExceptionAsync(context);
        }
    }

    private static async Task HandleExceptionAsync(HttpContext context)
    {
        if (context.Response.HasStarted)
        {
            return;
        }

        context.Response.Clear();
        context.Response.StatusCode = (int)HttpStatusCode.InternalServerError;
        if (context.Request.Path.StartsWithSegments("/api"))
        {
            context.Response.ContentType = "application/problem+json";
            await JsonSerializer.SerializeAsync(context.Response.Body, new ProblemDetails
            {
                Status = StatusCodes.Status500InternalServerError,
                Title = "حدث خطأ غير متوقع أثناء معالجة الطلب.",
                Extensions = { ["traceId"] = context.TraceIdentifier }
            });
            return;
        }

        context.Response.ContentType = "text/html; charset=utf-8";
        if (context.Request.Headers.ContainsKey("HX-Request"))
        {
            await context.Response.WriteAsync("<div class='rounded-2xl border border-red-200 bg-red-50 p-4 text-xs font-bold text-red-800'>حدث خطأ أثناء تنفيذ الطلب. أعد المحاولة لاحقًا أو تواصل مع الدعم.</div>");
            return;
        }

        var requestId = System.Net.WebUtility.HtmlEncode(context.TraceIdentifier);
        await context.Response.WriteAsync($"""
            <!doctype html>
            <html lang="ar" dir="rtl">
            <head><meta charset="utf-8"><meta name="viewport" content="width=device-width, initial-scale=1"><title>تعذر إكمال الطلب</title></head>
            <body style="margin:0;background:#f3f7f4;color:#1f2937;font-family:Arial,sans-serif">
                <main style="max-width:560px;margin:12vh auto;padding:32px;background:#fff;border:1px solid #e5e7eb;border-radius:24px;text-align:center">
                    <h1 style="margin:0 0 12px;color:#991b1b">تعذر إكمال الطلب</h1>
                    <p style="line-height:1.9">حدث خطأ غير متوقع. أعد المحاولة، وإذا استمرت المشكلة تواصل مع الدعم وأرسل رقم الطلب التالي.</p>
                    <p style="font-size:12px;color:#6b7280">رقم الطلب: <code>{requestId}</code></p>
                    <a href="/" style="display:inline-block;margin-top:12px;padding:12px 20px;background:#1b5e20;color:#fff;text-decoration:none;border-radius:12px">العودة للرئيسية</a>
                </main>
            </body>
            </html>
            """);
    }
}
