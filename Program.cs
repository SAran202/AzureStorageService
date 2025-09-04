using Azure;
using Azure.Data.Tables;
using Azure.Storage.Blobs;
using Microsoft.AspNetCore.Mvc;

var builder = WebApplication.CreateBuilder(args);
var config = builder.Configuration;

builder.Services.AddSingleton(x => new BlobServiceClient(config["Azure:AzureStorageConnectionString"]));
builder.Services.AddSingleton(x => new TableServiceClient(config["Azure:AzureStorageConnectionString"]));

builder.Services.AddControllers();
builder.Services.AddEndpointsApiExplorer();
builder.Services.AddSwaggerGen();

var app = builder.Build();

if (app.Environment.IsDevelopment())
{
    app.UseSwagger();
    app.UseSwaggerUI();
}

app.UseHttpsRedirection();

app.UseAuthorization();

app.MapPost("/upload", async ([FromServices] BlobServiceClient blobClient, IFormFile file) =>
{
    if (file == null || file.Length == 0 || !file.FileName.EndsWith(".pdf"))
        return Results.BadRequest("Invalid file. Only PDFs are allowed.");

    var container = blobClient.GetBlobContainerClient(config["Azure:BlobContainerName"]);
    await container.CreateIfNotExistsAsync();

    var blob = container.GetBlobClient(file.FileName);
    await using var stream = file.OpenReadStream();
    await blob.UploadAsync(stream, overwrite: true);

    return Results.Ok(new { FileName = file.FileName, Url = blob.Uri.ToString() });
}).DisableAntiforgery();

app.MapGet("/table/{tableName}/all", async (
    [FromServices] TableServiceClient tableServiceClient,
    string tableName) =>
{
    var tableClient = tableServiceClient.GetTableClient(tableName);

    try
    {
        Pageable<TableEntity> entities = tableClient.Query<TableEntity>();

        var results = entities.Select(e => e).ToList();

        return Results.Ok(results);
    }
    catch (RequestFailedException ex)
    {
        return Results.Problem($"Error fetching data: {ex.Message}", statusCode: ex.Status);
    }
});

app.Run();
