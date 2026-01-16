using System.ComponentModel;
using Microsoft.Agents.AI;
using Microsoft.Agents.AI.DevUI;
using Microsoft.Agents.AI.Workflows;
using Microsoft.Agents.AI.Hosting;
using Microsoft.Extensions.AI;
using OpenAI;
using OpenAI.Chat;
using System.ClientModel; // <-- Agrega este using
using System;
using System.IO;

var builder = WebApplication.CreateBuilder(args);

/*===========================================================
    CONFIGURACIÓN LM STUDIO
===========================================================*/

string lmUrl = builder.Configuration["LM_STUDIO_URL"] ?? "http://localhost:1234/v1";
string lmModel = builder.Configuration["LM_STUDIO_MODEL"] ?? "openai/gpt-oss-20b";
string lmKey = builder.Configuration["LM_STUDIO_KEY"] ?? "dummy_key"; // LMStudio no valida

// Crear cliente OpenAI apuntando a LM Studio
var openai = new OpenAIClient(
    new ApiKeyCredential(lmKey), // <-- Corrige aquí
    new OpenAIClientOptions
    {
        Endpoint = new Uri(lmUrl)
        // No hay propiedad ApiKey en OpenAIClientOptions
    }
);

// Crear ChatClient real para LM Studio
ChatClient chatClient = openai.GetChatClient(lmModel);

// Registrar ChatClient como servicio de Microsoft.Agents
builder.Services.AddChatClient(chatClient.AsIChatClient());

/*===========================================================
    AGENTES
===========================================================*/

//Programador
builder.AddAIAgent(
    "Programador",
    "Responde como lo haria un programador informático"
);

// Editor
builder.AddAIAgent("Meteorologo", (sp, key) =>
    new ChatClientAgent(
        chatClient.AsIChatClient(), // <-- Conversión explícita a IChatClient
        name: key,
        instructions:
            "Eres un ayudate ejemplar para consultar el tiempo",
		tools: new[] { AIFunctionFactory.Create(FormatStory),AIFunctionFactory.Create(GetWeather) }

    )
);

// Workflow: writer → editor
builder.AddWorkflow("publisher", (sp, key) =>
    AgentWorkflowBuilder.BuildSequential(
        workflowName: key,
        sp.GetRequiredKeyedService<AIAgent>("Meteorologo"),
        sp.GetRequiredKeyedService<AIAgent>("Programador")
    )
).AddAsAIAgent();

/*===========================================================
    DevUI
===========================================================*/

builder.Services.AddOpenAIResponses();
builder.Services.AddOpenAIConversations();

/*===========================================================
    ASP.NET Core
===========================================================*/

var app = builder.Build();

app.UseHttpsRedirection();

app.MapOpenAIResponses();
app.MapOpenAIConversations();

if (app.Environment.IsDevelopment())
{
    app.MapDevUI(); // http://localhost:xxxx/devui
}

app.Run();

/*===========================================================
    HELPERS PARA SUBIR ARCHIVOS
    El error "The provided URI is not a data URI" ocurre cuando
    la API espera un data URI (data:<mime>;base64,...) y se
    le pasa una ruta local o una URL normal.
===========================================================*/

static string ConvertFileToDataUri(string filePath, string mediaType = "application/pdf")
{
    // Lee el archivo y lo codifica como base64, formando un data URI
    byte[] bytes = File.ReadAllBytes(filePath);
    string base64 = Convert.ToBase64String(bytes);
    return $"data:{mediaType};base64,{base64}";
}

// Ejemplo de uso (no ejecutarlo automáticamente aquí; usar desde el código que realiza la subida):
// var filePath = "C:\\ruta\\a\\archivo.pdf";
// var dataUri = ConvertFileToDataUri(filePath);
// // Pasa 'dataUri' al método de la librería que espera un Data URI
// // en lugar de pasar la ruta del archivo o una URL.

/*===========================================================
    TOOL
===========================================================*/

[Description("Formats the story for publication, revealing its title.")]
string FormatStory(string title, string story) => $"""
**Title**: {title}

{story}
""";


//[Description("Get the weather for a given location.")]
//static string GetWeather([Description("The location to get the weather for.")] string location)
//	=> $"The weather in {location} is cloudy with a high of 15°C.";




[Description("Get the weather for a given location.")]
 static async Task<string> GetWeather(
	[Description("The location to get the weather for.")] string location)
{
	string apiKey = "6f46de3d201c4934662dc7d53e82f875"; // <-- remplazalo
	using var http = new HttpClient();

	var url =
		$"https://api.openweathermap.org/data/2.5/weather?q={location}&appid={apiKey}&units=metric&lang=es";

	var data = await http.GetFromJsonAsync<WeatherResponse>(url);

	if (data == null)
		return $"No pude obtener el clima para {location}.";

	string desc = data.Weather[0].Description;
	float temp = data.Main.Temp;
	float humidity = data.Main.Humidity;

	return $"En {location}: {desc}, temperatura {temp}°C, humedad {humidity}%";
}

public class WeatherResponse
{
	public WeatherInfo[] Weather { get; set; }
	public MainInfo Main { get; set; }
}

public class WeatherInfo
{
	public string Description { get; set; }
}

public class MainInfo
{
	public float Temp { get; set; }
	public float Humidity { get; set; }
}