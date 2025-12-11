//using System.Numerics;
//using Nethereum.ABI.FunctionEncoding.Attributes;

//namespace FishSupplyChain.Contracts.Errors
//{
//    // --------------------------
//    // Zero-parameter custom errors
//    // --------------------------
//    [Error("SupplyChain__OnlyAdmin")]
//    public class OnlyAdminError : IErrorDTO { }

//    [Error("SupplyChain__ParticipantNotAllowed")]
//    public class ParticipantNotAllowedError : IErrorDTO { }

//    [Error("SupplyChain__WithdrawalFailed")]
//    public class WithdrawalFailedError : IErrorDTO { }

//    [Error("SupplyChain__WithdrawalAmountCannotBeZero")]
//    public class WithdrawalAmountCannotBeZeroError : IErrorDTO { }

//    [Error("SupplyChain__AlreadyPaid")]
//    public class AlreadyPaidError : IErrorDTO { }

//    [Error("SupplyChain__ShipmentNotExist")]
//    public class ShipmentNotExistError : IErrorDTO { }

//    [Error("SupplyChain__AlreadyOwner")]
//    public class AlreadyOwnerError : IErrorDTO { }

//    [Error("SupplyChain__ZeroAddressNotAllowed")]
//    public class ZeroAddressNotAllowedError : IErrorDTO { }

//    [Error("SupplyChain__AdminCannotAssignSelf")]
//    public class AdminCannotAssignSelfError : IErrorDTO { }

//    [Error("SupplyChain__OnlyFarmerOrProcessor")]
//    public class OnlyFarmerOrProcessorError : IErrorDTO { }

//    [Error("SupplyChain__InvalidRole")]
//    public class InvalidRoleError : IErrorDTO { }

//    [Error("SupplyChain__DirectETHNotAllowed")]
//    public class DirectETHNotAllowedError : IErrorDTO { }

//    [Error("SupplyChain__InvalidFunctionCall")]
//    public class InvalidFunctionCallError : IErrorDTO { }

//    [Error("SupplyChain__OnlyOwnerCanGive")]
//    public class OnlyOwnerCanGiveError : IErrorDTO { }

//    [Error("SupplyChain__InvalidTransporter")]
//    public class InvalidTransporterError : IErrorDTO { }

//    [Error("SupplyChain__ReceiverNotAllowed")]
//    public class ReceiverNotAllowedError : IErrorDTO { }

//    [Error("SupplyChain__TransporterCannotBeReceiver")]
//    public class TransporterCannotBeReceiverError : IErrorDTO { }

//    [Error("SupplyChain__NotTheRecipient")]
//    public class NotTheRecipientError : IErrorDTO { }

//    [Error("SupplyChain__OwnerCannotBeRecipient")]
//    public class OwnerCannotBeRecipientError : IErrorDTO { }

//    [Error("SupplyChain__PriceCannotBeZero")]
//    public class PriceCannotBeZeroError : IErrorDTO { }

//    [Error("SupplyChain__TransporterCannotPay")]
//    public class TransporterCannotPayError : IErrorDTO { }

//    [Error("SupplyChain__OriginalOwnerCannotPayForTheirShipment")]
//    public class OriginalOwnerCannotPayForTheirShipmentError : IErrorDTO { }

//    // --------------------------
//    // Error with parameters
//    // --------------------------
//    [Error("SupplyChain__IncorrectPayment")]
//    public class IncorrectPaymentError : IErrorDTO
//    {
//        [Parameter("uint256", "expected", 1)]
//        public BigInteger Expected { get; set; }

//        [Parameter("uint256", "received", 2)]
//        public BigInteger Received { get; set; }
//    }
//}

using Nethereum.Util;

namespace FishSupplyChain.Contracts
{
    public static class ContractErrors
    {
        private static readonly Sha3Keccack keccak = new Sha3Keccack();

        private static readonly Dictionary<string, string> ErrorMessages = new()
        {
            // Built-in Error(string)
            { "0x08c379a0", "Generic revert with reason string" },

            // Custom contract errors
            { GetSelector("SupplyChain__OnlyAdmin()"), "Only the admin can perform this action" },
            { GetSelector("SupplyChain__ParticipantNotAllowed()"), "This participant is not allowed to perform this action" },
            { GetSelector("SupplyChain__WithdrawalFailed()"), "Withdrawal operation failed" },
            { GetSelector("SupplyChain__WithdrawalAmountCannotBeZero()"), "Withdrawal amount cannot be zero" },
            { GetSelector("SupplyChain__AlreadyPaid()"), "Shipment has already been paid for" },
            { GetSelector("SupplyChain__ShipmentNotExist()"), "Shipment does not exist" },
            { GetSelector("SupplyChain__AlreadyOwner()"), "This participant is already the owner of the shipment" },
            { GetSelector("SupplyChain__ZeroAddressNotAllowed()"), "Zero address is not allowed" },
            { GetSelector("SupplyChain__AdminCannotAssignSelf()"), "Admin cannot assign a role to themselves" },
            { GetSelector("SupplyChain__OnlyFarmerOrProcessor()"), "Only farmers or processors can perform this action" },
            { GetSelector("SupplyChain__InvalidRole()"), "The specified role is invalid" },
            { GetSelector("SupplyChain__DirectETHNotAllowed()"), "Direct ETH transfers are not allowed" },
            { GetSelector("SupplyChain__InvalidFunctionCall()"), "Invalid function call" },
            { GetSelector("SupplyChain__IncorrectPayment(uint256,uint256)"), "Incorrect payment amount provided" },
            { GetSelector("SupplyChain__OnlyOwnerCanGive()"), "Only the shipment owner can give access" },
            { GetSelector("SupplyChain__InvalidTransporter()"), "Invalid transporter specified" },
            { GetSelector("SupplyChain__ReceiverNotAllowed()"), "The receiver is not allowed for this shipment" },
            { GetSelector("SupplyChain__TransporterCannotBeReceiver()"), "Transporter cannot also be the receiver" },
            { GetSelector("SupplyChain__NotTheRecipient()"), "Caller is not the expected recipient" },
            { GetSelector("SupplyChain__OwnerCannotBeRecipient()"), "The shipment owner cannot also be the recipient" },
            { GetSelector("SupplyChain__PriceCannotBeZero()"), "Shipment price cannot be zero" },
            { GetSelector("SupplyChain__TransporterCannotPay()"), "Transporters are not allowed to make payments" },
            { GetSelector("SupplyChain__OriginalOwnerCannotPayForTheirShipment()"), "The original owner cannot pay for their own shipment" }
        };

        private static string GetSelector(string signature)
        {
            var hash = keccak.CalculateHash(signature);
            return "0x" + hash[..8];
        }

        public static string DecodeError(string revertData)
        {
            if (string.IsNullOrEmpty(revertData) || revertData.Length < 10)
                return "Transaction reverted without a reason";

            var selector = revertData[..10];
            if (ErrorMessages.TryGetValue(selector, out var message))
                return message;

            return $"Unknown contract error (selector {selector})";
        }
    }
}