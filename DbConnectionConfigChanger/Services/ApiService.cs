using System;
using System.Linq;
using System.Net;
using EasyHttp.Http;
using DbConnectionConfigChanger.Models;

namespace DbConnectionConfigChanger.Services
{
    public class ApiService
    {
        private const string ClientsApiUrlVariable = "LIS_CLIENTS_API_URL";

        public ClientData[] GetAllClients()
        {
            var apiUrl = Environment.GetEnvironmentVariable(ClientsApiUrlVariable)?.Trim();
            if (!Uri.TryCreate(apiUrl, UriKind.Absolute, out var uri) || uri.Scheme != Uri.UriSchemeHttps)
            {
                throw new InvalidOperationException($"Укажите HTTPS-адрес каталога УП в {ClientsApiUrlVariable}.");
            }

            try
            {
                var httpClient = new HttpClient();
                httpClient.Request.Accept = HttpContentTypes.ApplicationJson;
                var response = httpClient.Get(uri.AbsoluteUri);

                if (response.StatusCode != HttpStatusCode.OK)
                {
                    throw new Exception($"Ошибка получения данных с сервера. Код ответа: {response.StatusCode}");
                }

                return response.StaticBody<ClientData[]>();
            }
            catch (Exception ex)
            {
                throw new Exception($"Ошибка при обращении к API: {ex.Message}", ex);
            }
        }

        public ClientData GetClientById(long clientId)
        {
            try
            {
                var clients = GetAllClients();
                var client = clients.FirstOrDefault(c => c.Id == clientId);

                if (client == null)
                {
                    throw new Exception($"Клиент с номером {clientId} не найден");
                }

                return client;
            }
            catch (Exception ex)
            {
                throw new Exception($"Ошибка при обращении к API: {ex.Message}", ex);
            }
        }
    }
}
