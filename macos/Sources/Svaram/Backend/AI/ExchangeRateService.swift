import Foundation

/// Fetches daily USD -> INR FX rates with an injectable `URLSession`.
public enum ExchangeRateService {
    public static func fetchUSDToINRRate(session: URLSession = .shared) async -> (rate: Double, source: String)? {
        if let url = URL(string: "https://open.er-api.com/v6/latest/USD"),
           let (data, response) = try? await session.data(from: url),
           let http = response as? HTTPURLResponse, http.statusCode == 200,
           let json = try? JSONSerialization.jsonObject(with: data) as? [String: Any],
           let rates = json["rates"] as? [String: Any],
           let inr = rates["INR"] as? Double, inr > 0 {
            return (inr, "ExchangeRate-API")
        }

        if let url = URL(string: "https://api.frankfurter.dev/v1/latest?base=USD&symbols=INR"),
           let (data, response) = try? await session.data(from: url),
           let http = response as? HTTPURLResponse, http.statusCode == 200,
           let json = try? JSONSerialization.jsonObject(with: data) as? [String: Any],
           let rates = json["rates"] as? [String: Any],
           let inr = rates["INR"] as? Double, inr > 0 {
            return (inr, "European Central Bank (ECB)")
        }

        return nil
    }
}
