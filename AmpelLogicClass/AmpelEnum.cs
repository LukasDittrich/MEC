using System;
using System.Collections.Generic;
using System.Text;

namespace AmpelLib
{
	public static class AmpelEnum
	{

		public enum AmpelStateEnum
		{
			Aus = 0,
			Rot = 1,
			Gelb = 2,
			Grün = 3,
			RotGelb = 12,
		}
		public enum AmpelOperationMode
		{
			Aus = 0, // Ampel ist aus
			Standby = 1, // auf nicht vorfahrtsstraße blinkt gelb mit 1hz
			Intervall = 2, //Zeitgesteuert
			Abfrage = 3, //Alles rot bis abfrage Bei hoher auslastung Intervall
			Service = 4, // es werden nach und nach alle Farben einzel angesteuert
		}
		public enum AmpelRequest
		{
			Keine = 0, // intervall
					   // schleifen im boden bzw taster für fußgänger
			Anfrage1_11,
			Anfrage1_12,
			Anfrage1_13,
			Anfrage1_21,
			Anfrage1_22,
			Anfrage1_23,
			Anfrage2_12,
			Anfrage2_13,
			Anfrage2_21,
			Anfrage2_22,
			Anfrage2_23,
		}
		public enum AmpelEmergencyRequest
		{
			//Schalten alle ampeln der jeweiligen richting auf grün ausnahme Fußgänger
			NotfallAnfrage1_1,
			NotfallAnfrage1_2,
			NotfallAnfrage2_1,
			NotfallAnfrage2_2,



		}



	}
}
