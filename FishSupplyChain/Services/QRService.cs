using QRCoder;
using System.Drawing;

namespace FishSupplyChain.Services
{
    public class QRService
    {
        public byte[] GenerateShipmentQr(string shipmentId, string ipfsCid, string verifierBaseUrl)
        {
            string qrUrl = $"{verifierBaseUrl}/api/shipments/verify?shipmentId={shipmentId}&cid={ipfsCid}";

            Console.WriteLine($"Generating QR for URL: {qrUrl}");

            using (var qrGenerator = new QRCodeGenerator())
            using (var qrCodeData = qrGenerator.CreateQrCode(qrUrl, QRCodeGenerator.ECCLevel.Q))
            {
                var qrCode = new PngByteQRCode(qrCodeData);
                return qrCode.GetGraphic(5); // returns PNG bytes
            }
        }
    }
}

