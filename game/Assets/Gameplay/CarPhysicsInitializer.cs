using UnityEngine;

namespace ECDS
{
    /// <summary>
    /// Inicializa la física de todos los coches del garaje al iniciar
    /// </summary>
    public class CarPhysicsInitializer : MonoBehaviour
    {
        // Referencia al controlador de coche principal
        public ArcadeCarController carController;

        void Awake()
        {
            // Encontrar todos los objetos de coche con el tag PlayerCar
            GameObject[] carPrefabs = GameObject.FindGameObjectsWithTag("PlayerCar");
            
            Debug.Log($"[CarPhysicsInitializer] Encontrados {carPrefabs.Length} prefabs de coche");
            
            foreach (GameObject car in carPrefabs)
            {
                InitializeCarPhysics(car);
            }
        }

        void InitializeCarPhysics(GameObject car)
        {
            // 1. Asegurar que tenga Rigidbody
            Rigidbody rb = car.GetComponent<Rigidbody>();
            if (rb == null)
            {
                rb = car.AddComponent<Rigidbody>();
                rb.useGravity = false;
                rb.mass = 1500f;
                rb.constraints = RigidbodyConstraints.FreezeRotationX | RigidbodyConstraints.FreezeRotationZ;
                rb.centerOfMass = new Vector3(0f, -0.5f, 0f);
                Debug.Log($"[CarPhysics] Added Rigidbody to {car.name}");
            }

            // 2. Asegurar 4 WheelColliders
            WheelCollider[] wheels = car.GetComponentsInChildren<WheelCollider>();
            int currentWheelCount = wheels.Length;
            
            Debug.Log($"[CarPhysics] {car.name} tenía {currentWheelCount} WheelColliders");

            // Si tiene menos de 4, agregar los faltantes
            while (currentWheelCount < 4)
            {
                currentWheelCount++;
                // Crear objeto de rueda vacío
                GameObject wheelObj = new GameObject($"Wheel{currentWheelCount}");
                wheelObj.transform.SetParent(car.transform);
                
                WheelCollider wc = wheelObj.AddComponent<WheelCollider>();
                wc.radius = 0.35f;
                wc.mass = 25f;
                
                // Configuración de suspensión
                wc.suspensionSpring = new SpringConfig 
                { 
                    spring = 15000f, 
                    damping = 1000f 
                };
                
                // Fricción para manejo realista
                wc.forwardFriction = new WheelFrictionCurve { stiffness = 10000f, slope = 0.6f };
                wc.sidewaysFriction = new WheelFrictionCurve { stiffness = 10000f, slope = 0.6f };
                
                Debug.Log($"[CarPhysics] Added WheelCollider {currentWheelCount} to {car.name}");
            }

            // 3. Configurar Visual de ruedas si existen
            for (int i = 0; i < 4; i++)
            {
                WheelCollider wc = car.GetComponentsInChildren<WheelCollider>()[i];
                Transform wheelTransform = wc.transform;
                
                // Posiciones típicas de ruedas en un coche
                float xPos = (i < 2) ? -1.2f : 1.2f; // Izquierda/derecha
                float yPos = 0.8f; // Altura del suelo
                float zPos = (i % 2 == 0) ? -1.5f : 1.5f; // Delantera/trasera
                
                wc.transform.localPosition = new Vector3(xPos, yPos, zPos);
                
                // Buscar objeto visual de la rueda
                Transform visual = wc.transform.Find("WheelVisual");
                if (visual != null)
                {
                    visual.localPosition = wc.transform.localPosition;
                    // Rotar la rueda para que esté vertical
                    visual.localRotation = Quaternion.Euler(90f, 0f, 0f);
                    
                    // Encontrar el renderer de la rueda
                    MeshRenderer rend = visual.GetComponent<MeshRenderer>();
                    if (rend != null)
                    {
                        // Asegurar que la rueda sea visible
                        rend.enabled = true;
                    }
                }
            }

            // 4. Configurar el ArcadeCarController si existe
            ArcadeCarController controller = car.GetComponent<ArcadeCarController>();
            if (controller != null)
            {
                // Verificar que el controller tenga referencias a las ruedas
                if (controller.wheelColliders == null || controller.wheelColliders.Length < 4)
                {
                    // Asignar los wheel colliders encontrados
                    WheelCollider[] allWheels = car.GetComponentsInChildren<WheelCollider>();
                    controller.wheelColliders = allWheels;
                    Debug.Log($"[CarPhysics] Set wheelColliders for {car.name}");
                }
                
                // Configurar parámetros del motor
                if (controller.maxEngineRPM == 0f)
                    controller.maxEngineRPM = 6500f;
                    
                if (controller.idleRPM == 0f)
                    controller.idleRPM = 800f;
                    
                if (motorTorque == 0f && controller.motorTorque > 0)
                    controller.motorTorque = 400f;
            }

            Debug.Log($"[CarPhysics] Physics initialized successfully for {car.name}");
        }
    }
}
