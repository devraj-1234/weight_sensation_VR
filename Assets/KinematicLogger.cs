using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;
using System.IO;

public class KinematicLogger : MonoBehaviour
{
    [Header("Data Labeling")]
    [Tooltip("Set this BEFORE pressing play. E.g., 0 for empty hand, 0.5 for 500g, 1.0 for 1kg")]
    public string weightLabel = "0";

    private UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable targetInteractable;

    // File Management
    private string currentFilePath;
    private StreamWriter writer;
    private bool isRecording = false;
    private int sessionCount = 1;

    // Physics tracking variables
    private Transform trackedController; // Dynamically locks onto the real hand
    private Vector3 initialPosition;     // Anchors the lift to 0,0,0
    private Vector3 previousPosition;
    private Vector3 previousVelocity;
    private Quaternion previousRotation;

    void Awake()
    {
        targetInteractable = GetComponent<UnityEngine.XR.Interaction.Toolkit.Interactables.XRGrabInteractable>();
        if (targetInteractable == null)
        {
            Debug.LogError("KinematicLogger: Please attach this script to the object with the XRGrabInteractable!");
        }
    }

    void OnEnable()
    {
        targetInteractable.selectEntered.AddListener(StartRecording);
        targetInteractable.selectExited.AddListener(StopRecording);
    }

    void OnDisable()
    {
        targetInteractable.selectEntered.RemoveListener(StartRecording);
        targetInteractable.selectExited.RemoveListener(StopRecording);
    }

    private void StartRecording(SelectEnterEventArgs args)
    {
        // Lock onto the physical controller
        trackedController = args.interactorObject.transform;

        // --- NEW FOLDER LOGIC ---
        // Define the path to the "Data" folder inside the Assets folder
        string dataDirectory = Path.Combine(Application.dataPath, "Data");

        // If the "Data" folder doesn't exist yet, create it automatically
        if (!Directory.Exists(dataDirectory))
        {
            Directory.CreateDirectory(dataDirectory);
        }

        // Create a new continuous file for this specific grab INSIDE the Data folder
        string fileName = $"Telemetry_{weightLabel}kg_Grab{sessionCount}_{System.DateTime.Now:HHmmss}.csv";
        currentFilePath = Path.Combine(dataDirectory, fileName);
        // ------------------------
        
        writer = new StreamWriter(currentFilePath, true);
        writer.WriteLine("timestamp,pos_x,pos_y,pos_z,rot_x,rot_y,rot_z,rot_w,vel_x,vel_y,vel_z,acc_x,acc_y,acc_z,ang_vel_x,ang_vel_y,ang_vel_z,power,weight_label");

        // Initialize trackers to the CONTROLLER'S exact starting state
        initialPosition = trackedController.position;
        previousPosition = trackedController.position;
        previousVelocity = Vector3.zero;
        previousRotation = trackedController.rotation;
        
        isRecording = true;
        Debug.Log($"Grabbed! Recording continuous trajectory to: {currentFilePath}");
    }

    private void StopRecording(SelectExitEventArgs args)
    {
        isRecording = false;
        if (writer != null)
        {
            writer.Flush();
            writer.Close();
            writer = null;
        }
        
        sessionCount++; // Increment so the next grab makes a new file
        Debug.Log("Released. File saved.");
    }

    void FixedUpdate()
    {
        if (!isRecording || trackedController == null || writer == null) return;

        float time = Time.time;
        float dt = Time.fixedDeltaTime;

        // Read from the physical controller
        Vector3 absolutePos = trackedController.position;
        Quaternion rot = trackedController.rotation;

        // Translation-Invariant Position (Starts at 0,0,0)
        Vector3 relativePos = absolutePos - initialPosition;

        // Pure Kinematic Derivations
        Vector3 vel = (absolutePos - previousPosition) / dt;
        previousPosition = absolutePos;

        Vector3 acc = (vel - previousVelocity) / dt;
        previousVelocity = vel;

        Quaternion deltaRot = rot * Quaternion.Inverse(previousRotation);
        previousRotation = rot;

        deltaRot.ToAngleAxis(out float angle, out Vector3 axis);
        if (angle > 180f) angle -= 360f;

        Vector3 angVel = Vector3.zero;
        if (Mathf.Abs(angle) > Mathf.Epsilon)
        {
            angVel = (axis.normalized * (angle * Mathf.Deg2Rad)) / dt;
        }

        // Physics-Informed Power Proxy
        float power = (acc.x * vel.x) + ((acc.y + 9.81f) * vel.y) + (acc.z * vel.z);

        // Write row
        string row = $"{time:F4},{relativePos.x:F4},{relativePos.y:F4},{relativePos.z:F4},{rot.x:F4},{rot.y:F4},{rot.z:F4},{rot.w:F4},{vel.x:F4},{vel.y:F4},{vel.z:F4},{acc.x:F4},{acc.y:F4},{acc.z:F4},{angVel.x:F4},{angVel.y:F4},{angVel.z:F4},{power:F4},{weightLabel}";
        
        writer.WriteLine(row);
    }
}