namespace Atlas.Modules.Incidents.ResilienceLab;

/// <summary>Thrown by <see cref="CommandCenterClient"/> when fault injection is set to <see cref="ResilienceFaultMode.Exception"/> and the probabilistic check fires — simulates NOVA's Command Center rejecting or failing to accept a notification.</summary>
public sealed class CommandCenterUnavailableException(string message) : Exception(message);
