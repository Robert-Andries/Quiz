using System.Net;
using System.Net.Http;
using System.Text;
using Newtonsoft.Json;
using Quiz.DomainLayer.Entities;
using Quiz.DomainLayer.Value_Objects;

namespace Quiz.WPFUI.Utilities;

public enum SubmissionResult
{
    Success,
    SessionExpired,
    Rejected,
    Unavailable
}

public static class Extensions
{
    /// <summary>
    /// Fetches statistics for the given quiz using the provided HttpClient and populates the Statistics object.
    /// </summary>
    /// <param name="statistics">The destination object for the statistics</param>
    /// <param name="client">HttpClient who has the base address set to the api endpoint</param>
    /// <param name="quiz">Source for calculating statistics</param>
    /// <returns>The outcome of one submission attempt.</returns>
    /// <exception cref="InvalidOperationException">Base address of client is null</exception>
    public static async Task<SubmissionResult> GetStatistics(this Statistics statistics, HttpClient client,
        Quiz.DomainLayer.Entities.Quiz quiz)
    {
        if (client.BaseAddress == null)
            throw new InvalidOperationException("Client base address is not set.");
        try
        {
            var submission = new QuizSubmission(quiz.QuizId, quiz.Answer);
            var jsonText = JsonConvert.SerializeObject(submission);
            using var body = new StringContent(jsonText, Encoding.UTF8, "application/json");
            using var response = await client.PostAsync("", body);
            if (response.StatusCode == HttpStatusCode.NotFound)
                return SubmissionResult.SessionExpired;
            if (response.StatusCode is HttpStatusCode.RequestTimeout or HttpStatusCode.TooManyRequests
                || (int)response.StatusCode >= 500)
                return SubmissionResult.Unavailable;
            if (!response.IsSuccessStatusCode)
                return SubmissionResult.Rejected;

            var content = await response.Content.ReadAsStringAsync();
            JsonConvert.PopulateObject(content, statistics);
            return SubmissionResult.Success;
        }
        catch (Exception ex) when (ex is HttpRequestException or OperationCanceledException or JsonException)
        {
            return SubmissionResult.Unavailable;
        }
    }
}
