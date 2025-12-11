using FishSupplyChain.Contracts;
using FishSupplyChain.Contracts.ContractEvents;
using FishSupplyChain.Contracts.ContractFunctions;
using FishSupplyChain.Data;
using FishSupplyChain.Dtos;
using FishSupplyChain.Enums;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Nethereum.Contracts;
using Nethereum.JsonRpc.Client;
using Nethereum.Web3;
using Nethereum.Web3.Accounts;
using System.Numerics;

namespace FishSupplyChain.Services
{
    public class FishSupplyChainContractService
    {
        private readonly Web3 _web3;
        private readonly string _contractAddress;
        private readonly string _abi;
        private readonly FishSupplyChainDbContext dbContext;
        private readonly BlockchainSettings settings;

        // Set up connection to blockchain
        public FishSupplyChainContractService(IOptions<BlockchainSettings> config, FishSupplyChainDbContext _dbContext)
        {
            settings = config.Value;
            var rpcUrl = Environment.GetEnvironmentVariable("BLOCKCHAIN_RPC_URL") ?? settings.RpcUrl;
            var privateKey = Environment.GetEnvironmentVariable("BLOCKCHAIN_PRIVATE_KEY") ?? settings.PrivateKey;
            _contractAddress = Environment.GetEnvironmentVariable("BLOCKCHAIN_CONTRACT_ADDRESS") ?? settings.ContractAddress;
            dbContext = _dbContext;

            var account = new Account(privateKey);
            _web3 = new Web3(account, rpcUrl);

            var abiPath = Path.Combine(Directory.GetCurrentDirectory(), "Contracts", "FishSupplyChain.abi.json");
            _abi = File.ReadAllText(abiPath);
        }


        // Assign a role to a participant in the supply chain
        public async Task<string?> AssignSupplyChainRoleAsync(string participant, int roleInt)
        {
            try
            {
                var assignSupplyChainMessage = new AssignSupplyChainRoleFunction
                {
                    Participant = participant,
                    RoleInt = roleInt
                };

                var transactionHandler = _web3.Eth.GetContractTransactionHandler<AssignSupplyChainRoleFunction>();

                using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(5)); // Timeout

                var transactionReceipt = await transactionHandler
                    .SendRequestAndWaitForReceiptAsync(_contractAddress, assignSupplyChainMessage, cts.Token);

                if (transactionReceipt == null)
                {
                    Console.WriteLine("Transaction receipt is null. Transaction may not have been mined.");
                    return null;
                }

                if (transactionReceipt.Status.Value == 1)
                {
                    Console.WriteLine($"✅ Transaction mined successfully. Hash: {transactionReceipt.TransactionHash}");
                    // Decode and display events
                    var eventLogs = transactionReceipt.DecodeAllEvents<ParticipantAssignedRoleEventDTO>();
                    if (eventLogs != null && eventLogs.Count > 0)
                    {
                        foreach (var log in eventLogs)
                        {
                            Console.WriteLine($"📢 Participant assigned role:");
                            Console.WriteLine($"   Address: {log.Event.Participant}");
                            Console.WriteLine($"   Role: {log.Event.Role}");

                            var user = await dbContext.Users
                                        .Include(u => u.Wallet)
                                        .FirstOrDefaultAsync(u => u.Wallet.Address == log.Event.Participant);

                            if (user != null)
                            {
                                user.Role = (FishSupplyChainRole)log.Event.Role;
                                await dbContext.SaveChangesAsync();
                                Console.WriteLine($"✅ Database updated for user {user.Email} with role {user.Role}");
                            }
                        }
                    }
                    return transactionReceipt.TransactionHash;
                }
                else
                {
                    Console.WriteLine($"❌ Transaction failed. Hash: {transactionReceipt.TransactionHash}");

                    // --- Proper way to get revert data ---
                    string decodedMessage;
                    try
                    {
                        // This returns either a human-readable string OR raw hex (custom error selector + args)
                        var revertData = await _web3.Eth.GetContractTransactionErrorReason
                            .SendRequestAsync(transactionReceipt.TransactionHash);

                        if (string.IsNullOrEmpty(revertData))
                        {
                            decodedMessage = "Revert reason not available (empty response).";
                        }
                        else if (revertData.StartsWith("0x"))
                        {
                            // custom error or raw revert data — decode selector via helper
                            decodedMessage = ContractErrors.DecodeError(revertData);
                        }
                        else
                        {
                            // plain revert string (require/revert with string)
                            decodedMessage = revertData;
                        }
                    }
                    catch (Exception ex)
                    {
                        decodedMessage = $"Failed to fetch revert reason: {ex.Message}";
                    }

                    Console.WriteLine($"Revert reason: {decodedMessage}");
                    return transactionReceipt.TransactionHash;
                }
            }
            catch (TaskCanceledException)
            {
                Console.WriteLine("Transaction timed out before it was mined.");
                return null;
            }
            catch (RpcResponseException rpcEx)
            {
                // Try to extract useful data from RpcResponseException.Data if present
                try
                {
                    if (rpcEx.Data != null)
                    {
                        var dataStr = rpcEx.Data.ToString() ?? rpcEx.Message;
                        if (dataStr.StartsWith("0x"))
                            Console.WriteLine($"RPC revert selector: {ContractErrors.DecodeError(dataStr)}");
                        else
                            Console.WriteLine($"RPC Error data: {dataStr}");
                    }
                    else
                    {
                        Console.WriteLine($"RPC Error: {rpcEx.Message}");
                    }
                }
                catch
                {
                    Console.WriteLine($"RPC Error: {rpcEx.Message}");
                }

                return null;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"Unexpected error: {ex.Message}");
                return null;
            }
        }


        // Record a shipment in the supply chain
        public async Task<ShipmentResultDto?> RecordShipmentAsync(string pk, string shipmentHash, decimal price)
        {
            try
            {
                // Connect with the sender’s private key
                var userAccount = new Account(pk);
                var userWeb3 = new Web3(userAccount, settings.RpcUrl);

                // Convert price → Wei
                var priceInWei = Web3.Convert.ToWei(price);

                // Prepare function call
                var recordShipmentMessage = new RecordShipmentFunction
                {
                    ShipmentHash = shipmentHash,
                    Price = priceInWei
                };

                var transactionHandler = userWeb3.Eth.GetContractTransactionHandler<RecordShipmentFunction>();

                using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(5)); // prevent infinite wait

                // Send transaction + wait for mining
                var transactionReceipt = await transactionHandler
                    .SendRequestAndWaitForReceiptAsync(_contractAddress, recordShipmentMessage, cts.Token);

                if (transactionReceipt == null)
                {
                    Console.WriteLine("❌ No transaction receipt received. Tx might be stuck in mempool.");
                    return null;
                }

                if (transactionReceipt.Status.Value == 1)
                {
                    Console.WriteLine($"✅ Shipment recorded. Tx: {transactionReceipt.TransactionHash}");

                    // Decode ShipmentRecorded events
                    var eventLogs = transactionReceipt.DecodeAllEvents<ShipmentRecordedEventDTO>();
                    if (eventLogs != null && eventLogs.Count > 0)
                    {
                        var shipmentId = (int)eventLogs[0].Event.ShipmentId;

                        return new ShipmentResultDto
                        {
                            TransactionHash = transactionReceipt.TransactionHash,
                            ShipmentId = shipmentId
                        };
                    }
                    else
                    {
                        Console.WriteLine("⚠️ Transaction mined but no ShipmentRecorded event found.");
                        return new ShipmentResultDto
                        {
                            TransactionHash = transactionReceipt.TransactionHash,
                            ShipmentId = -1 // sentinel for “unknown shipment id”
                        };
                    }
                }
                else
                {
                    Console.WriteLine($"❌ Transaction failed. Tx: {transactionReceipt.TransactionHash}");
                    string decodedMessage;
                    try
                    {
                        var revertData = await userWeb3.Eth.GetContractTransactionErrorReason
                            .SendRequestAsync(transactionReceipt.TransactionHash);

                        if (string.IsNullOrEmpty(revertData))
                        {
                            decodedMessage = "Revert reason not available (empty response).";
                        }
                        else if (revertData.StartsWith("0x"))
                        {
                            decodedMessage = ContractErrors.DecodeError(revertData);
                        }
                        else
                        {
                            decodedMessage = revertData; // plain revert string
                        }
                    }
                    catch (Exception ex)
                    {
                        decodedMessage = $"Failed to fetch revert reason: {ex.Message}";
                    }

                    Console.WriteLine($"Revert reason: {decodedMessage}");
                    return null;
                }
            }
            catch (TaskCanceledException)
            {
                Console.WriteLine("⏳ Transaction timed out before mining.");
                return null;
            }
            catch (RpcResponseException rpcEx)
            {
                if (rpcEx.Data != null)
                {
                    var dataStr = rpcEx.Data.ToString() ?? rpcEx.Message;
                    if (dataStr.StartsWith("0x"))
                        Console.WriteLine($"RPC revert selector: {ContractErrors.DecodeError(dataStr)}");
                    else
                        Console.WriteLine($"RPC Error data: {dataStr}");
                }
                else
                {
                    Console.WriteLine($"⚡ RPC Error: {rpcEx.Message}");
                }
                return null;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"🔥 Unexpected error: {ex.Message}");
                return null;
            }
        }

        // Pay for a shipment in the supply chain
        public async Task<ShipmentResultDto?> PayForShipmentAsync(string pk, int shipmentId, decimal amount)
        {
            try
            {
                // Connect with sender’s private key
                var userAccount = new Account(pk);
                var userWeb3 = new Web3(userAccount, settings.RpcUrl);

                // Convert to Wei
                var amountInWei = Web3.Convert.ToWei(amount);

                // Prepare function call
                var payForShipmentMessage = new PayForShipmentFunction
                {
                    ShipmentId = new BigInteger(shipmentId),
                    AmountToSend = amountInWei
                };

                var transactionHandler = userWeb3.Eth.GetContractTransactionHandler<PayForShipmentFunction>();

                using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(5));

                try
                {
                    var callResult = await transactionHandler.CreateTransactionInputEstimatingGasAsync(_contractAddress, payForShipmentMessage);
                    Console.WriteLine($"Call result: {callResult}");
                }
                catch (Exception ex)
                {
                    Console.WriteLine($"Revert on call: {ex.Message}");
                }

                var transactionReceipt = await transactionHandler
                    .SendRequestAndWaitForReceiptAsync(_contractAddress, payForShipmentMessage, cts.Token);

                if (transactionReceipt == null)
                {
                    Console.WriteLine("❌ No transaction receipt received. Tx might be stuck.");
                    return null;
                }

                if (transactionReceipt.Status.Value == 1)
                {
                    Console.WriteLine($"✅ Shipment payment successful. Tx: {transactionReceipt.TransactionHash}");

                    // Decode ShipmentPaidAndTransferred event
                    var eventLogs = transactionReceipt.DecodeAllEvents<ShipmentPaidAndTransferredEventDTO>();
                    if (eventLogs != null && eventLogs.Count > 0)
                    {
                        var e = eventLogs[0].Event;
                        Console.WriteLine($"📢 Shipment Paid & Transferred:");
                        Console.WriteLine($"   ShipmentId: {e.ShipmentId}");
                        Console.WriteLine($"   New Owner: {e.NewOwner}");
                        Console.WriteLine($"   Old Owner: {e.OldOwner}");
                        Console.WriteLine($"   Price: {Web3.Convert.FromWei(e.Price)} ETH");
                        var shipment = await dbContext.Shipments
                            .FirstOrDefaultAsync(s => s.IdOnBlockchain == (int)e.ShipmentId);

                        if (shipment != null)
                        {
                            shipment.IsPaid = true;
                            shipment.InTransit = false;
                            shipment.PaidForByBuyerHash = transactionReceipt.TransactionHash;

                            await dbContext.SaveChangesAsync();
                            Console.WriteLine($"✅ Shipment {shipment.Id} updated in DB: IsPaid = true, InTransit = false");
                        }

                        return new ShipmentResultDto
                        {
                            TransactionHash = transactionReceipt.TransactionHash,
                            ShipmentId = (int)e.ShipmentId
                        };
                    }
                    else
                    {
                        Console.WriteLine("⚠️ Tx mined but no ShipmentPaidAndTransferred event found.");
                        return new ShipmentResultDto
                        {
                            TransactionHash = transactionReceipt.TransactionHash,
                            ShipmentId = shipmentId
                        };
                    }
                }
                else
                {
                    Console.WriteLine($"❌ Transaction failed. Tx: {transactionReceipt.TransactionHash}");

                    string decodedMessage;
                    try
                    {
                        var revertData = await userWeb3.Eth.GetContractTransactionErrorReason
                            .SendRequestAsync(transactionReceipt.TransactionHash);

                        if (string.IsNullOrEmpty(revertData))
                        {
                            decodedMessage = "Revert reason not available.";
                        }
                        else if (revertData.StartsWith("0x"))
                        {
                            decodedMessage = ContractErrors.DecodeError(revertData);
                        }
                        else
                        {
                            decodedMessage = revertData;
                        }
                    }
                    catch (Exception ex)
                    {
                        decodedMessage = $"Failed to fetch revert reason: {ex.Message}";
                    }

                    Console.WriteLine($"Revert reason: {decodedMessage}");
                    return null;
                }
            }
            catch (TaskCanceledException)
            {
                Console.WriteLine("⏳ Payment transaction timed out.");
                return null;
            }
            catch (RpcResponseException rpcEx)
            {
                if (rpcEx.Data != null)
                {
                    var dataStr = rpcEx.Data.ToString() ?? rpcEx.Message;
                    if (dataStr.StartsWith("0x"))
                        Console.WriteLine($"RPC revert selector: {ContractErrors.DecodeError(dataStr)}");
                    else
                        Console.WriteLine($"RPC Error data: {dataStr}");
                }
                else
                {
                    Console.WriteLine($"⚡ RPC Error: {rpcEx.Message}");
                }
                return null;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"🔥 Unexpected error: {ex}");
                return null;
            }
        }

        // Give a shipment to a transporter
        public async Task<ShipmentInTransitDto?> GiveTransporterAsync(
            string pk,
            int shipmentId,
            string transporter,
            string receiver)
        {
            try
            {
                // Connect user wallet
                var userAccount = new Account(pk);
                var userWeb3 = new Web3(userAccount, settings.RpcUrl);

                // Prepare function call
                var giveTransporterMessage = new GiveTransporterFunction
                {
                    ShipmentId = new BigInteger(shipmentId),
                    Transporter = transporter,
                    Receiver = receiver
                };

                var transactionHandler =
                    userWeb3.Eth.GetContractTransactionHandler<GiveTransporterFunction>();

                using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(5));

                // Send tx and wait for mining
                var txReceipt = await transactionHandler
                    .SendRequestAndWaitForReceiptAsync(_contractAddress, giveTransporterMessage, cts.Token);

                if (txReceipt == null)
                {
                    Console.WriteLine("❌ No transaction receipt received.");
                    return null;
                }

                if (txReceipt.Status.Value == 1)
                {
                    Console.WriteLine($"✅ Shipment given to transporter. Tx: {txReceipt.TransactionHash}");

                    // Decode ShipmentInTransit events
                    var eventLogs = txReceipt.DecodeAllEvents<ShipmentInTransitEventDTO>();

                    if (eventLogs != null && eventLogs.Count > 0)
                    {
                        var ev = eventLogs[0].Event;
                        var shipment = await dbContext.Shipments
                            .FirstOrDefaultAsync(s => s.IdOnBlockchain == (int)ev.ShipmentId);

                        if (shipment != null)
                        {
                            shipment.InTransit = true;
                            shipment.GivenToTransporterHash = txReceipt.TransactionHash;
                            await dbContext.SaveChangesAsync();
                            Console.WriteLine($"✅ Shipment {shipment.Id} updated in DB: InTransit = true");
                        }
                        return new ShipmentInTransitDto
                        {
                            TransactionHash = txReceipt.TransactionHash,
                            ShipmentId = (int)ev.ShipmentId,
                            Transporter = ev.Transporter,
                            Recipient = ev.Recipient
                        };
                    }
                    else
                    {
                        Console.WriteLine("⚠️ No ShipmentInTransit event found.");
                        return new ShipmentInTransitDto
                        {
                            TransactionHash = txReceipt.TransactionHash,
                            ShipmentId = -1,
                            Transporter = transporter,
                            Recipient = receiver
                        };
                    }
                }
                else
                {
                    Console.WriteLine($"❌ Transaction failed. Tx: {txReceipt.TransactionHash}");

                    var revertReason = await userWeb3.Eth
                        .GetContractTransactionErrorReason
                        .SendRequestAsync(txReceipt.TransactionHash);

                    Console.WriteLine($"Revert reason: {revertReason}");
                    return null;
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"🔥 Unexpected error: {ex.Message}");
                return null;
            }
        }


        // Get the hash of a shipment by its ID
        public async Task<string?> GetShipmentHashAsync(int shipmentId)
        {
            try 
            {
                GetShipmentHashFunction getShipmentHashMessage = new()
                {
                    ShipmentId = new BigInteger(shipmentId)
                };
                var queryHandler = _web3.Eth.GetContractQueryHandler<GetShipmentHashFunction>();
                var shipmentHash = await queryHandler.QueryAsync<string>(_contractAddress, getShipmentHashMessage);
                return shipmentHash;
            }
            catch (RpcResponseException rpcEx)
            {
                // Try to parse revert reason (custom error or string)
                if (rpcEx.Data != null)
                {
                    var dataStr = rpcEx.Data.ToString() ?? rpcEx.Message;

                    if (dataStr.StartsWith("0x"))
                    {
                        // Attempt custom error decode
                        Console.WriteLine($"⚠️ Contract revert: {ContractErrors.DecodeError(dataStr)}");
                    }
                    else
                    {
                        Console.WriteLine($"⚠️ Contract revert: {dataStr}");
                    }
                }
                else
                {
                    Console.WriteLine($"⚠️ RPC Error: {rpcEx.Message}");
                }

                return null; // signify failure
            }
            catch (Exception ex)
            {
                Console.WriteLine($"🔥 Unexpected error: {ex.Message}");
                return null;
            }
        }

        // Get a shipment by its ID
        public async Task<ShipmentDTO> GetShipmentAsync(int shipmentId)
        {
            GetShipmentFunction getShipmentMessage = new()
            {
                ShipmentId = new BigInteger(shipmentId)
            };
            var queryHandler = _web3.Eth.GetContractQueryHandler<GetShipmentFunction>();
            var shipment = await queryHandler.QueryAsync<ShipmentDTO>(_contractAddress, getShipmentMessage);
            return shipment;
        }

        // Get role of a participant in the supply chain
        public async Task<int> GetParticipantRoleAsync(string participant)
        {
            GetParticipantRoleFunction getParticipantRoleMessage = new()
            {
                Participant = participant
            };
            var queryHandler = _web3.Eth.GetContractQueryHandler<GetParticipantRoleFunction>();
            var role = await queryHandler.QueryAsync<byte>(_contractAddress, getParticipantRoleMessage);
            return role;
        }

        // Get the current shipment counter
        public async Task<BigInteger> GetShipmentCounterAsync()
        {
            GetShipmentCounterFunction getShipmentCounterMessage = new();
            var queryHandler = _web3.Eth.GetContractQueryHandler<GetShipmentCounterFunction>();
            var shipmentCounter = await queryHandler.QueryAsync<BigInteger>(_contractAddress, getShipmentCounterMessage);
            return shipmentCounter;
        }

        // Get the price of a shipment by its ID 
        public async Task<BigInteger> GetShipmentPriceAsync(int shipmentId)
        {
            GetShipmentPriceFunction getShipmentPriceMessage = new()
            {
                ShipmentId = new BigInteger(shipmentId)
            };
            var queryHandler = _web3.Eth.GetContractQueryHandler<GetShipmentPriceFunction>();
            var price = await queryHandler.QueryAsync<BigInteger>(_contractAddress, getShipmentPriceMessage);
            return price;
        }

        // Check if a shipment is in transit
        public async Task<bool?> IsInTransitAsync(int shipmentId)
        {
            try
            {
                var isInTransitMessage = new IsInTransitFunction
                {
                    ShipmentId = new BigInteger(shipmentId)
                };

                var queryHandler = _web3.Eth.GetContractQueryHandler<IsInTransitFunction>();
                bool inTransit = await queryHandler.QueryAsync<bool>(_contractAddress, isInTransitMessage);
                return inTransit;
            }
            catch (RpcResponseException rpcEx)
            {
                if (rpcEx.Data != null)
                {
                    var dataStr = rpcEx.Data.ToString() ?? rpcEx.Message;
                    if (dataStr.StartsWith("0x"))
                        Console.WriteLine($"⚠️ Contract revert: {ContractErrors.DecodeError(dataStr)}");
                    else
                        Console.WriteLine($"⚠️ Contract revert: {dataStr}");
                }
                else
                {
                    Console.WriteLine($"⚠️ RPC Error: {rpcEx.Message}");
                }
                return null;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"🔥 Unexpected error: {ex.Message}");
                return null;
            }
        }

        // Get the caller’s balance
        public async Task<BigInteger?> GetBalanceAsync(string pk)
        {
            try
            {
                var userAccount = new Account(pk);
                var userWeb3 = new Web3(userAccount, settings.RpcUrl);
                var getBalanceMessage = new GetBalanceFunction();
                var queryHandler = userWeb3.Eth.GetContractQueryHandler<GetBalanceFunction>();
                BigInteger balance = await queryHandler.QueryAsync<BigInteger>(_contractAddress, getBalanceMessage);
                return balance;
            }
            catch (RpcResponseException rpcEx)
            {
                if (rpcEx.Data != null)
                {
                    var dataStr = rpcEx.Data.ToString() ?? rpcEx.Message;
                    if (dataStr.StartsWith("0x"))
                        Console.WriteLine($"⚠️ Contract revert: {ContractErrors.DecodeError(dataStr)}");
                    else
                        Console.WriteLine($"⚠️ Contract revert: {dataStr}");
                }
                else
                {
                    Console.WriteLine($"⚠️ RPC Error: {rpcEx.Message}");
                }
                return null;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"🔥 Unexpected error: {ex.Message}");
                return null;
            }
        }

        // Withdraw funds (transaction)
        public async Task<string?> WithdrawAsync()
        {
            try
            {
                var withdrawMessage = new WithdrawFunction();
                var transactionHandler = _web3.Eth.GetContractTransactionHandler<WithdrawFunction>();

                using var cts = new CancellationTokenSource(TimeSpan.FromMinutes(5));

                var receipt = await transactionHandler.SendRequestAndWaitForReceiptAsync(_contractAddress, withdrawMessage, cts.Token);

                if (receipt == null)
                {
                    Console.WriteLine("❌ No transaction receipt. Tx might be stuck.");
                    return null;
                }

                if (receipt.Status.Value == 1)
                {
                    Console.WriteLine($"✅ Withdraw successful. Tx: {receipt.TransactionHash}");
                    return receipt.TransactionHash;
                }
                else
                {
                    Console.WriteLine($"❌ Withdraw failed. Tx: {receipt.TransactionHash}");

                    // Fetch revert reason
                    string decodedMessage;
                    try
                    {
                        var revertData = await _web3.Eth.GetContractTransactionErrorReason.SendRequestAsync(receipt.TransactionHash);
                        decodedMessage = string.IsNullOrEmpty(revertData) ? "Revert reason not available" : ContractErrors.DecodeError(revertData);
                    }
                    catch (Exception ex)
                    {
                        decodedMessage = $"Failed to fetch revert reason: {ex.Message}";
                    }

                    Console.WriteLine($"Revert reason: {decodedMessage}");
                    return receipt.TransactionHash;
                }
            }
            catch (TaskCanceledException)
            {
                Console.WriteLine("⏳ Transaction timed out before mining.");
                return null;
            }
            catch (RpcResponseException rpcEx)
            {
                Console.WriteLine($"⚡ RPC Error: {rpcEx.Message}");
                return null;
            }
            catch (Exception ex)
            {
                Console.WriteLine($"🔥 Unexpected error: {ex.Message}");
                return null;
            }
        }

    }
}
