using System;
using System.Collections.Generic;
using System.Text;
using static AmpelLib.AmpelEnum;
namespace AmpelLib
{
	public class AmpelReturnClass
	{
		public AmpelStateEnum Ampel1_11 { get; set; }
		public AmpelStateEnum Ampel1_12 { get; set; }
		public AmpelStateEnum Ampel1_13 { get; set; }
		public AmpelStateEnum Ampel1_21 { get; set; }
		public AmpelStateEnum Ampel1_22 { get; set; }
		public AmpelStateEnum Ampel1_23 { get; set; }
		public AmpelStateEnum Ampel2_11 { get; set; }
		public AmpelStateEnum Ampel2_12 { get; set; }
		public AmpelStateEnum Ampel2_13 { get; set; }
		public AmpelStateEnum Ampel2_21 { get; set; }
		public AmpelStateEnum Ampel2_22 { get; set; }
		public AmpelStateEnum Ampel2_23 { get; set; }
		public AmpelOperationMode OperationMode { get; set; }
		public AmpelRequest CurrentRequest { get; set; }
		public AmpelStateEnum CurrentState { get; set; } 
	}
}
