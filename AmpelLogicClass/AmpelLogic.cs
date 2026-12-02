using System;
using System.Collections.Generic;
using System.Text;
using static AmpelLib.AmpelEnum;
namespace AmpelLib
{
	public class AmpelLogic
	{
		public event EventHandler<AmpelReturnClass> AmpelChaged; // Jedes mall wenn die schleife weiter rückt
		public Action SyncIntervall; // Die takt Gebung der ampel
		public Action<AmpelRequest> Anfrage; //normale Anfragen
		public Action<AmpelEmergencyRequest> NotfallAnfrage; //Anfrage Wird sofort Beabeitet Wenn Mehr als1. Anfrage Vorliegt Wird sie Gelöscht;
		public Action<AmpelEmergencyRequest> NotfallAnfrageLöschen; //Anfrage Wird Gelöscht wenn noch eine anleigr wird diese beabeitet;
		public Action<AmpelOperationMode> BetribsModusÄndern; // Ändert den betribs Modus
		private int StepCounter { get; set; } // Aktueller Schrittketten Stand
		private int WaitCounter { get; set; } // der counter auf welchen der step counter wartet
		private int WaitTime { get; set; } // den Wert den Wait counter Erreichen muss // -1 == Unendlich & Wait Wird immer auf 0 Gesetzt
		private Action WaitEnded { get; set; } // Returns True IF Wait is Finished
		private AmpelOperationMode CurrentOperationMode { get; set; } // aktueller betribsmodus
		private AmpelReturnClass CurrentState { get; set => AmpelChaged?.Invoke(this, CurrentState); } = new AmpelReturnClass(); // aktueller stand der ampel
		
		// RequestList
		List<AmpelRequest> AmpelRequestList { get; set; } = new List<AmpelRequest>();
		List<AmpelEmergencyRequest> AmpelEmergencyRequestList { get; set; } = new List<AmpelEmergencyRequest>();






		public AmpelLogic(CancellationToken ct)
		{
			AmpelArbeit(ct);
			Anfrage += ProcessRequest;
			NotfallAnfrage += ProccessEmergencyRequest;
			NotfallAnfrageLöschen += ReleaseEmergencyRequest;
			SyncIntervall += Intervall;
			BetribsModusÄndern += ChangeRunningMode;
			WaitEnded += SchrittKette;
		}

		private async Task AmpelArbeit(CancellationToken ct)
		{

		}

		private void SchrittKette() //AA
		{ 
			switch (StepCounter)
			{
				case 0:
					break;
				case 1:
					break;
				case 2:
					break;
				case 3:
					break; 
				case 4:
					break;








				default:
					break;
			}
		}







		void Intervall()
		{
			if (CurrentOperationMode != AmpelOperationMode.Aus && WaitTime != -1)
			{
				WaitCounter++;

			}
			else 
			{
				WaitCounter = 0;
			}
			if (WaitCounter >= WaitTime) 
			{
			WaitEnded.Invoke();
			WaitCounter = 0;
			}

		}
		#region Process Requests
		private void ProcessRequest(AmpelRequest request)
		{
			AmpelRequestList.Add(request);
		}
		private void ProccessEmergencyRequest(AmpelEmergencyRequest request)
		{
			AmpelEmergencyRequestList.Add(request);
		}
		private void ReleaseEmergencyRequest(AmpelEmergencyRequest request)
		{
			do
			{
				AmpelEmergencyRequestList.Remove(request);
			}
			while (AmpelEmergencyRequestList.Contains(request));


		}
		private void ChangeRunningMode(AmpelOperationMode mode)
		{
			CurrentOperationMode = mode;
		}
		#endregion
	}
}
