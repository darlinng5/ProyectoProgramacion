using System;
using System.IO;
using System.Net;
using System.Text;
using System.Text.Json;
using System.Threading.Tasks;
using System.Drawing.Printing;

class Program
{
    private static HttpListener listener;
    private static string defaultPrinterName = "";

    static async Task Main(string[] args)
    {
        Console.WriteLine("=== IMPRESORA TÉRMICA - SERVIDOR LOCAL ===");
        Console.WriteLine("Iniciando servidor en http://localhost:8080/");

        // Obtener impresora por defecto
        GetDefaultPrinter();

        // Configurar listener HTTP
        listener = new HttpListener();
        listener.Prefixes.Add("http://localhost:8080/");

        try
        {
            listener.Start();
            Console.WriteLine($"✅ Servidor iniciado correctamente");
            Console.WriteLine($"🖨️  Impresora seleccionada: {defaultPrinterName}");
            Console.WriteLine("\n--- Esperando peticiones ---");
            Console.WriteLine("Presiona Ctrl+C para salir\n");

            // Escuchar peticiones
            while (true)
            {
                var context = await listener.GetContextAsync();
                _ = Task.Run(() => HandleRequest(context));
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"❌ Error: {ex.Message}");
        }
        finally
        {
            listener?.Stop();
        }
    }

    static async Task HandleRequest(HttpListenerContext context)
    {
        var request = context.Request;
        var response = context.Response;

        try
        {
            Console.WriteLine($"📨 Petición recibida: {request.HttpMethod} {request.Url}");

            // Manejar diferentes endpoints
            if (request.HttpMethod == "GET" && request.Url.AbsolutePath == "/")
            {
                // Endpoint para verificar estado del servicio
                Console.WriteLine("🔍 Verificando estado del servicio");

                string statusResponse = JsonSerializer.Serialize(new
                {
                    status = "online",
                    message = "Servicio de impresión activo",
                    printer = defaultPrinterName,
                    timestamp = DateTime.Now
                });

                byte[] statusBuffer = Encoding.UTF8.GetBytes(statusResponse);
                response.ContentType = "application/json";
                response.ContentLength64 = statusBuffer.Length;
                response.StatusCode = 200;

                // Headers CORS
                response.Headers.Add("Access-Control-Allow-Origin", "*");
                response.Headers.Add("Access-Control-Allow-Methods", "GET, POST, OPTIONS");
                response.Headers.Add("Access-Control-Allow-Headers", "Content-Type");

                await response.OutputStream.WriteAsync(statusBuffer, 0, statusBuffer.Length);
                response.OutputStream.Close();

                Console.WriteLine($"✅ Estado enviado: {statusResponse}\n");
            }
            else if (request.HttpMethod == "POST" && request.Url.AbsolutePath == "/print")
            {
                // Leer JSON del body
                string json = "";
                using (var reader = new StreamReader(request.InputStream, request.ContentEncoding))
                {
                    json = await reader.ReadToEndAsync();
                }

                Console.WriteLine($"📄 JSON recibido: {json}");

                // Parsear JSON
                var invoiceData = JsonSerializer.Deserialize<InvoiceRequest>(json);
                Console.WriteLine($"🧾 Número de factura: {invoiceData.InvoiceNumber}");

                // Imprimir
                bool success = PrintInvoice(invoiceData.InvoiceNumber);

                // Responder a la web
                string responseText = success ?
                    JsonSerializer.Serialize(new { status = "success", message = "Factura impresa correctamente" }) :
                    JsonSerializer.Serialize(new { status = "error", message = "Error al imprimir" });

                byte[] buffer = Encoding.UTF8.GetBytes(responseText);
                response.ContentType = "application/json";
                response.ContentLength64 = buffer.Length;
                response.StatusCode = success ? 200 : 500;

                // Agregar headers CORS para Angular
                response.Headers.Add("Access-Control-Allow-Origin", "*");
                response.Headers.Add("Access-Control-Allow-Methods", "POST, OPTIONS");
                response.Headers.Add("Access-Control-Allow-Headers", "Content-Type");

                await response.OutputStream.WriteAsync(buffer, 0, buffer.Length);
                response.OutputStream.Close();

                Console.WriteLine($"✅ Respuesta enviada: {responseText}\n");
            }
            // Manejar OPTIONS (preflight CORS)
            else if (request.HttpMethod == "OPTIONS")
            {
                response.Headers.Add("Access-Control-Allow-Origin", "*");
                response.Headers.Add("Access-Control-Allow-Methods", "GET, POST, OPTIONS");
                response.Headers.Add("Access-Control-Allow-Headers", "Content-Type");
                response.StatusCode = 200;
                response.OutputStream.Close();
                Console.WriteLine("🔄 Preflight CORS manejado");
            }
            else
            {
                Console.WriteLine($"❌ Endpoint no encontrado: {request.HttpMethod} {request.Url.AbsolutePath}");
                response.StatusCode = 404;
                response.OutputStream.Close();
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"❌ Error procesando petición: {ex.Message}");
            response.StatusCode = 500;
            response.OutputStream.Close();
        }
    }

    static void GetDefaultPrinter()
    {
        try
        {
            PrinterSettings settings = new PrinterSettings();
            defaultPrinterName = settings.PrinterName;

            if (string.IsNullOrEmpty(defaultPrinterName))
            {
                Console.WriteLine("⚠️  No se encontró impresora por defecto");
                defaultPrinterName = "Sin impresora";
            }
        }
        catch (Exception ex)
        {
            Console.WriteLine($"⚠️  Error obteniendo impresora: {ex.Message}");
            defaultPrinterName = "Error";
        }
    }

    static bool PrintInvoice(string invoiceNumber)
    {
        try
        {
            Console.WriteLine($"🖨️  Imprimiendo factura: {invoiceNumber}");

            // Crear documento de impresión
            PrintDocument printDoc = new PrintDocument();
            printDoc.PrinterSettings.PrinterName = defaultPrinterName;

            // Configurar contenido a imprimir
            printDoc.PrintPage += (sender, e) =>
            {
                // Texto simple para prueba
                string content = $"""
                    ================================
                         FACTURA DE PRUEBA
                    ================================
                    
                    Número: {invoiceNumber}
                    Fecha: {DateTime.Now:dd/MM/yyyy HH:mm}
                    
                    --------------------------------
                    Producto: Prueba de impresión
                    Cantidad: 1
                    Precio: $0.00
                    --------------------------------
                    
                    TOTAL: $0.00
                    
                    ¡Gracias por su compra!
                    
                    ================================
                    """;

                // Imprimir el texto
                e.Graphics.DrawString(content,
                    new System.Drawing.Font("Arial", 8),
                    System.Drawing.Brushes.Black,
                    new System.Drawing.RectangleF(0, 0, e.PageBounds.Width, e.PageBounds.Height));
            };

            // Enviar a impresora
            printDoc.Print();

            Console.WriteLine($"✅ Factura {invoiceNumber} enviada a impresora");
            return true;
        }
        catch (Exception ex)
        {
            Console.WriteLine($"❌ Error imprimiendo: {ex.Message}");
            return false;
        }
    }
}

// Clase para deserializar el JSON
public class InvoiceRequest
{
    public string InvoiceNumber { get; set; } = "";
}