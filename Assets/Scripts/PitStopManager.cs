using System.Collections;
using TMPro;
using UnityEngine;
using UnityEngine.XR.Interaction.Toolkit;

public class PitStopManager : MonoBehaviour
{
    public enum PitState
    {
        WaitingToStart,
        DrivingIn,
        ChangingTires,
        Completed,
        DrivingOut
    }

    [Header("1. Objek Mobil & Titik Jalur Pit Lane")]
    [Tooltip("Tarik objek 'race' dari Hierarchy ke sini")]
    public Transform carTransform;
    [Tooltip("Empty Object di belakang mobil sebagai titik awal mobil masuk Pit Lane")]
    public Transform startPoint;
    [Tooltip("(Opsional) Empty Object di depan mobil sebagai titik keluar setelah ganti ban selesai")]
    public Transform exitPoint;

    [Header("2. Dua Socket As Roda & Ban (Lama & Baru)")]
    public XRSocketInteractor socket1;
    public XRSocketInteractor socket2;
    public XRGrabInteractable banLama1;
    public XRGrabInteractable banLama2;
    public XRGrabInteractable banBaru1;
    public XRGrabInteractable banBaru2;

    [Header("3. Pengaturan Gerak Mobil")]
    [Tooltip("Jika dicentang, mobil otomatis masuk Pit Stop setelah jeda autoStartDelay tanpa perlu klik tombol Mulai")]
    public bool autoStart = false;
    public float autoStartDelay = 3f;
    public float driveInDuration = 3f;
    public bool driveOutAfterComplete = true;
    public float driveOutDelay = 1.2f;
    public float driveOutDuration = 2.5f;

    [Header("4. Roda Tambahan untuk Animasi Putar (Opsional)")]
    [Tooltip("Tarik wheel-front-right & wheel-back-right jika ingin ikut berputar saat mobil jalan")]
    public Transform[] extraWheels;
    public float wheelSpinSpeed = 720f;

    [Header("5. UI World Space & Audio (Opsional)")]
    public TMP_Text statusText;
    public TMP_Text timerText;
    [Tooltip("Tarik objek 'btn_reset' agar hanya muncul setelah mobil pergi")]
    public GameObject resetButtonObject;
    public AudioSource audioSource;
    public AudioClip sfxTireSnap;
    public AudioClip sfxComplete;

    private PitState currentState = PitState.WaitingToStart;
    private float pitTimer = 0f;
    private bool isTimerRunning = false;

    // Posisi awal yang dicatat otomatis saat Start()
    private Vector3 pitBoxPos;
    private Quaternion pitBoxRot;
    private Vector3 banBaru1StartPos, banBaru2StartPos;
    private Quaternion banBaru1StartRot, banBaru2StartRot;

    private XRGrabInteractable installedTire1;
    private XRGrabInteractable installedTire2;

    private void Awake()
    {
        // Hindari bentrok dengan Starting Selected Interactable saat frame pertama
        if (socket1 != null) socket1.startingSelectedInteractable = null;
        if (socket2 != null) socket2.startingSelectedInteractable = null;
    }

    private void Start()
    {
        if (carTransform != null)
        {
            pitBoxPos = carTransform.position;
            pitBoxRot = carTransform.rotation;
        }

        if (banBaru1 != null)
        {
            banBaru1StartPos = banBaru1.transform.position;
            banBaru1StartRot = banBaru1.transform.rotation;
        }

        if (banBaru2 != null)
        {
            banBaru2StartPos = banBaru2.transform.position;
            banBaru2StartRot = banBaru2.transform.rotation;
        }

        if (socket1 != null) socket1.selectEntered.AddListener(OnSocketSelectEntered);
        if (socket2 != null) socket2.selectEntered.AddListener(OnSocketSelectEntered);
        if (banBaru1 != null) banBaru1.selectExited.AddListener(OnNewTireReleased);
        if (banBaru2 != null) banBaru2.selectExited.AddListener(OnNewTireReleased);

        ResetPitStop();
    }

    private void OnDestroy()
    {
        if (socket1 != null) socket1.selectEntered.RemoveListener(OnSocketSelectEntered);
        if (socket2 != null) socket2.selectEntered.RemoveListener(OnSocketSelectEntered);
        if (banBaru1 != null) banBaru1.selectExited.RemoveListener(OnNewTireReleased);
        if (banBaru2 != null) banBaru2.selectExited.RemoveListener(OnNewTireReleased);
    }

    private void OnNewTireReleased(SelectExitEventArgs args)
    {
        // Jika dilepas di lantai (bukan masuk socket), aktifkan gravitasi normal
        XRGrabInteractable tire = args.interactableObject as XRGrabInteractable;
        if (tire == null || tire.isSelected) return;
        Rigidbody rb = tire.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.isKinematic = false;
            rb.useGravity = true;
        }
    }

    private IEnumerator AutoStartRoutine()
    {
        UpdateUI($"Mobil segera masuk dalam {autoStartDelay:0} detik...");
        yield return new WaitForSeconds(autoStartDelay);
        if (currentState == PitState.WaitingToStart)
        {
            StartPitStop();
        }
    }

    private void Update()
    {
        if (isTimerRunning)
        {
            pitTimer += Time.deltaTime;
            if (timerText != null)
            {
                timerText.text = $"{pitTimer:00.00} dtk";
            }
        }
    }

    private void LateUpdate()
    {
        // Pastikan ban tetap menempel sempurna pada mobil saat menunggu/masuk/keluar
        if (currentState == PitState.WaitingToStart || currentState == PitState.DrivingIn)
        {
            SyncLockedTire(banLama1, socket1);
            SyncLockedTire(banLama2, socket2);
        }
        else if (currentState == PitState.DrivingOut)
        {
            SyncLockedTire(installedTire1, socket1);
            SyncLockedTire(installedTire2, socket2);
        }
    }

    /// <summary>
    /// Hubungkan ke Tombol UI "MULAI / PANGGIL MOBIL"
    /// </summary>
    public void StartPitStop()
    {
        if (currentState != PitState.WaitingToStart) return;
        StopAllCoroutines();
        StartCoroutine(DriveInRoutine());
    }

    /// <summary>
    /// Hubungkan ke Tombol UI "RESET"
    /// </summary>
    public void ResetPitStop()
    {
        StopAllCoroutines();
        currentState = PitState.WaitingToStart;
        pitTimer = 0f;
        isTimerRunning = false;
        installedTire1 = null;
        installedTire2 = null;

        if (timerText != null) timerText.text = "00.00 dtk";
        if (resetButtonObject != null) resetButtonObject.SetActive(false);

        // Matikan socket sementara agar ban bisa dipindah bersih
        SetSocketsActive(false);

        // Kembalikan mobil ke titik awal (jika startPoint diisi), atau tetap di Pit Box
        if (carTransform != null)
        {
            if (startPoint != null)
            {
                carTransform.position = startPoint.position;
                carTransform.rotation = startPoint.rotation;
            }
            else
            {
                carTransform.position = pitBoxPos;
                carTransform.rotation = pitBoxRot;
            }
        }

        // Kunci ban lama menempel di as roda mobil saat mobil menunggu/masuk
        LockTireToSocket(banLama1, socket1);
        LockTireToSocket(banLama2, socket2);

        // Kembalikan ban baru ke rak/posisi awal
        ResetNewTire(banBaru1, banBaru1StartPos, banBaru1StartRot);
        ResetNewTire(banBaru2, banBaru2StartPos, banBaru2StartRot);

        UpdateUI("SIAP PIT STOP!\nTekan tombol MULAI untuk panggil mobil.");

        if (autoStart)
        {
            StartCoroutine(AutoStartRoutine());
        }
    }

    private IEnumerator DriveInRoutine()
    {
        currentState = PitState.DrivingIn;
        UpdateUI("Mobil F1 masuk ke Pit Lane...");

        if (carTransform != null && startPoint != null)
        {
            Vector3 fromPos = startPoint.position;
            Quaternion fromRot = startPoint.rotation;
            float elapsed = 0f;

            while (elapsed < driveInDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / driveInDuration);
                // Ease-out (melambat halus seperti mengerem)
                float smoothT = 1f - Mathf.Pow(1f - t, 3f);

                carTransform.position = Vector3.Lerp(fromPos, pitBoxPos, smoothT);
                carTransform.rotation = Quaternion.Slerp(fromRot, pitBoxRot, smoothT);

                SyncLockedTire(banLama1, socket1);
                SyncLockedTire(banLama2, socket2);
                SpinExtraWheels(1f - t);

                yield return null;
            }

            carTransform.position = pitBoxPos;
            carTransform.rotation = pitBoxRot;
        }

        // Mobil berhenti di Pit Box -> aktifkan interaksi ganti ban & mulai timer
        ReleaseTireForGrab(banLama1, socket1);
        ReleaseTireForGrab(banLama2, socket2);
        SetSocketsActive(true);

        // Pasang ban lama ke socket agar tidak jatuh sebelum dicabut pemain
        AttachTireToSocketViaManager(socket1, banLama1);
        AttachTireToSocketViaManager(socket2, banLama2);

        currentState = PitState.ChangingTires;
        pitTimer = 0f;
        isTimerRunning = true;
        UpdateUI("GANTI 2 BAN SEKARANG!\nTerpasang: 0 / 2");
    }

    private void OnSocketSelectEntered(SelectEnterEventArgs args)
    {
        if (currentState != PitState.ChangingTires) return;

        XRGrabInteractable grabbed = args.interactableObject as XRGrabInteractable;
        if (grabbed == null) return;

        // Mainkan suara klik setiap kali ban baru masuk socket
        if (IsNewTire(grabbed) && audioSource != null && sfxTireSnap != null)
        {
            audioSource.PlayOneShot(sfxTireSnap);
        }

        CheckCompletion();
    }

    private void CheckCompletion()
    {
        bool s1HasNew = HasNewTire(socket1, out XRGrabInteractable t1);
        bool s2HasNew = HasNewTire(socket2, out XRGrabInteractable t2);

        int count = (s1HasNew ? 1 : 0) + (s2HasNew ? 1 : 0);

        if (s1HasNew && s2HasNew)
        {
            isTimerRunning = false;
            currentState = PitState.Completed;
            installedTire1 = t1;
            installedTire2 = t2;

            if (audioSource != null && sfxComplete != null)
            {
                audioSource.PlayOneShot(sfxComplete);
            }

            UpdateUI($"PIT STOP SELESAI!\nWaktu Kamu: {pitTimer:00.00} Detik");

            if (driveOutAfterComplete && exitPoint != null)
            {
                StartCoroutine(DriveOutRoutine());
            }
            else if (resetButtonObject != null)
            {
                resetButtonObject.SetActive(true);
            }
        }
        else
        {
            UpdateUI($"GANTI 2 BAN SEKARANG!\nTerpasang: {count} / 2");
        }
    }

    private IEnumerator DriveOutRoutine()
    {
        yield return new WaitForSeconds(driveOutDelay);

        currentState = PitState.DrivingOut;
        SetSocketsActive(false);

        // Kunci kedua ban baru ke as roda agar ikut melaju bersama mobil
        LockTireToSocket(installedTire1, socket1);
        LockTireToSocket(installedTire2, socket2);

        if (carTransform != null && exitPoint != null)
        {
            Vector3 fromPos = carTransform.position;
            Quaternion fromRot = carTransform.rotation;
            float elapsed = 0f;

            while (elapsed < driveOutDuration)
            {
                elapsed += Time.deltaTime;
                float t = Mathf.Clamp01(elapsed / driveOutDuration);
                // Ease-in (akselerasi keluar pit lane)
                float smoothT = t * t;

                carTransform.position = Vector3.Lerp(fromPos, exitPoint.position, smoothT);
                carTransform.rotation = Quaternion.Slerp(fromRot, exitPoint.rotation, smoothT);

                SyncLockedTire(installedTire1, socket1);
                SyncLockedTire(installedTire2, socket2);
                SpinExtraWheels(t);

                yield return null;
            }
        }

        UpdateUI($"SELESAI! Waktu: {pitTimer:00.00} dtk\nTekan RESET untuk main lagi.");
        if (resetButtonObject != null) resetButtonObject.SetActive(true);
    }

    // --- Helper Methods ---

    private bool IsNewTire(XRGrabInteractable interactable)
    {
        return interactable != null && (interactable == banBaru1 || interactable == banBaru2);
    }

    private bool HasNewTire(XRSocketInteractor socket, out XRGrabInteractable tire)
    {
        tire = null;
        if (socket == null || !socket.hasSelection) return false;
        XRGrabInteractable selected = socket.firstInteractableSelected as XRGrabInteractable;
        if (IsNewTire(selected))
        {
            tire = selected;
            return true;
        }
        return false;
    }

    private void SetSocketsActive(bool active)
    {
        if (socket1 != null) socket1.socketActive = active;
        if (socket2 != null) socket2.socketActive = active;
    }

    private void LockTireToSocket(XRGrabInteractable tire, XRSocketInteractor socket)
    {
        if (tire == null || socket == null) return;
        tire.enabled = false;
        Rigidbody rb = tire.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            rb.isKinematic = true;
        }
        SyncLockedTire(tire, socket);
    }

    private void SyncLockedTire(XRGrabInteractable tire, XRSocketInteractor socket)
    {
        if (tire == null || socket == null) return;
        Transform target = socket.attachTransform != null ? socket.attachTransform : socket.transform;
        tire.transform.position = target.position;
        tire.transform.rotation = target.rotation;
    }

    private void ReleaseTireForGrab(XRGrabInteractable tire, XRSocketInteractor socket)
    {
        if (tire == null || socket == null) return;
        SyncLockedTire(tire, socket);
        Rigidbody rb = tire.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.isKinematic = false;
            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
        }
        tire.enabled = true;
    }

    private void AttachTireToSocketViaManager(XRSocketInteractor socket, XRGrabInteractable tire)
    {
        if (socket == null || tire == null || socket.interactionManager == null) return;
        socket.interactionManager.SelectEnter((IXRSelectInteractor)socket, (IXRSelectInteractable)tire);
    }

    private void ResetNewTire(XRGrabInteractable tire, Vector3 pos, Quaternion rot)
    {
        if (tire == null) return;
        tire.enabled = true;
        Rigidbody rb = tire.GetComponent<Rigidbody>();
        if (rb != null)
        {
            rb.velocity = Vector3.zero;
            rb.angularVelocity = Vector3.zero;
            // Kunci diam rapi di tumpukan sampai diambil pemain
            rb.isKinematic = true;
        }
        tire.transform.position = pos;
        tire.transform.rotation = rot;
    }

    private void SpinExtraWheels(float speedFactor)
    {
        if (extraWheels == null) return;
        float angle = wheelSpinSpeed * Mathf.Max(0.2f, speedFactor) * Time.deltaTime;
        foreach (Transform w in extraWheels)
        {
            if (w != null) w.Rotate(Vector3.right, angle, Space.Self);
        }
    }

    private void UpdateUI(string message)
    {
        if (statusText != null) statusText.text = message;
    }
}
