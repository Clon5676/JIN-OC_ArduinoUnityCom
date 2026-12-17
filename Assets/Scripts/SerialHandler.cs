using System;
using System.Text;
using UnityEngine;

public class SerialHandler : MonoBehaviour
{
	private SafeSerial _serial;

	[SerializeField] private string serialPort;
	[SerializeField] [Min(0)] private int baudrate;
	private const float OpenAttemptDelay = 5;
	private float _lastOpenAttemptTime = -OpenAttemptDelay;

	[SerializeField] private Component river;
	private Rigidbody2D _riverRigidbody2D;
	private SpriteRenderer _riverSprite;

	[SerializeField] private LightController lightController;

	private const int HeaderSize = 1;
	private const string RiverHeader = "R";
	private const string SpeedHeader = "S";
	private string _header;

	void Start()
	{
		_riverRigidbody2D = river.GetComponentInParent<Rigidbody2D>();
		_riverSprite = river.GetComponentInParent<SpriteRenderer>();

		_serial = new SafeSerial(serialPort, baudrate);
		_serial.NewLine = "\n";
		OpenSerial();
	}

	private bool OpenSerial()
	{
		if (Time.time < _lastOpenAttemptTime + OpenAttemptDelay) return false;
		_lastOpenAttemptTime = Time.time;

		_serial.PortName =  serialPort;
		if (!_serial.Open()) {
			return false;
		}

		_header = null;
		Debug.Log($"Serial opened on {serialPort}");
		return true;
	}

	byte[] SerialRead(int bytesToRead)
	{
		byte[] incomingData = new byte[bytesToRead];
		var bytesRead = 0;
		while (_serial.IsOpen && bytesRead < bytesToRead)
		{
			bytesRead += _serial.Read(incomingData, bytesRead, bytesToRead - bytesRead);
		}

		return _serial.IsOpen ? incomingData : Array.Empty<byte>();
	}

	private static int PayloadSize(string header)
	{
		switch (header) {
		case RiverHeader:
			return sizeof(byte);
		case SpeedHeader:
			return sizeof(float);
		default:
			return -1;
		}
	}

	void Update()
	{
		if (!_serial.IsOpen && !OpenSerial()) return;

		while (_serial.IsOpen) {
			if (_header == null) {
				if (_serial.BytesToRead < HeaderSize) return;
				byte[] headerBytes = SerialRead(HeaderSize);
				if (headerBytes.Length == 0) return;
				_header = Encoding.ASCII.GetString(headerBytes, 0, HeaderSize);
			}

			int size = PayloadSize(_header);
			if (size < 0) {
				Debug.LogWarning($"Unknown header: {_header}");
				_header = null;
				continue;
			}

			if (!_serial.IsOpen || _serial.BytesToRead < size) return;

			byte[] payload = SerialRead(size);
			string header = _header;
			_header = null;
			if (payload.Length == 0) return;

			HandleMessage(header, payload);
		}
	}

	private void HandleMessage(string header, byte[] payload)
	{
		switch (header) {
		case RiverHeader:
			switch (payload[0]) {
			case 0:
				_riverRigidbody2D.simulated = false;
				_riverSprite.color = RiverColors.Dry;
				break;
			case 1:
				_riverRigidbody2D.simulated = true;
				_riverSprite.color = RiverColors.Wet;
				break;
			default:
				Debug.LogError($"Unknown value for river: {payload[0]}");
				break;
			}

			break;
		case SpeedHeader:
			lightController.UpdateTimerMultiplier(BitConverter.ToSingle(payload, 0));
			break;
		}
	}

	public void SetLed(bool newState)
	{
		_serial.WriteLine(newState ? "LED ON" : "LED OFF");
	}

	private void OnDestroy()
	{
		_serial.Close();
	}
}
