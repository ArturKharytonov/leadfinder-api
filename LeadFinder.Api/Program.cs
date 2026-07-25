using LeadFinder.Application;
using LeadFinder.Api.Workers;
using LeadFinder.Domain.Constants;
using LeadFinder.Infrastructure;
using LeadFinder.Persistence;
using System.Text.Json.Serialization;

var builder = WebApplication.CreateBuilder(args);

builder.Services.AddControllers()
    .AddJsonOptions(options =>
    {
        options.JsonSerializerOptions.Converters.Add(new JsonStringEnumConverter());
    });
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddApplication();
builder.Services.AddInfrastructure();
builder.Services.AddPersistence();
builder.Services.AddHostedService<SearchRunBackgroundWorker>();

builder.Services.AddCors(options =>
{
    options.AddPolicy("spa", policy =>
    {
        policy
            .AllowAnyOrigin()
            .AllowAnyHeader()
            .AllowAnyMethod();
    });
});

builder.Services.AddSingleton<IReadOnlyList<string>>(DefaultLocations.All);

var app = builder.Build();

app.UseHttpsRedirection();
app.UseCors("spa");
app.MapControllers();

app.Run();
