import { useEffect, useState } from 'react'
import { Icon } from 'leaflet'
import { MapContainer, Marker, Popup, TileLayer, useMap } from 'react-leaflet'
import { Link } from 'react-router'
import 'leaflet/dist/leaflet.css'
import pinUrl from 'leaflet/dist/images/marker-icon.png'
import pinRetinaUrl from 'leaflet/dist/images/marker-icon-2x.png'
import shadowUrl from 'leaflet/dist/images/marker-shadow.png'
import { formatLocation, type CenterMarker } from '../presentation'

const centerIcon = new Icon({
  iconUrl: pinUrl,
  iconRetinaUrl: pinRetinaUrl,
  shadowUrl,
  iconSize: [25, 41],
  iconAnchor: [12, 41],
  popupAnchor: [1, -34],
  shadowSize: [41, 41],
})

function FitMarkers({ markers }: { markers: CenterMarker[] }) {
  const map = useMap()
  useEffect(() => {
    map.fitBounds(markers.map(({ position }) => position), { padding: [32, 32], maxZoom: 14 })
  }, [map, markers])
  return null
}

export default function CenterMap({ markers }: { markers: CenterMarker[] }) {
  const [tilesFailed, setTilesFailed] = useState(false)

  return (
    <>
      <MapContainer
        className="isolate z-0 h-80 w-full rounded-lg border border-light-outline-variant bg-soft-blue sm:h-96"
        bounds={markers.map(({ position }) => position)}
        boundsOptions={{ padding: [32, 32], maxZoom: 14 }}
        scrollWheelZoom={false}
      >
        <FitMarkers markers={markers} />
        <TileLayer
          url="https://tile.openstreetmap.org/{z}/{x}/{y}.png"
          attribution={'&copy; <a href="https://www.openstreetmap.org/copyright">OpenStreetMap</a> contributors'}
          maxZoom={19}
          eventHandlers={{ tileerror: () => setTilesFailed(true), tileload: () => setTilesFailed(false) }}
        />
        {markers.map(({ center, position }) => (
          <Marker key={center.id} position={position} icon={centerIcon} title={center.name} alt={center.name}>
            <Popup>
              <strong className="text-light-primary">{center.name}</strong>
              <p>{center.address} · {formatLocation(center)}</p>
              <Link className="font-semibold underline" to={`/centros/${center.id}`}>Ver ficha</Link>
            </Popup>
          </Marker>
        ))}
      </MapContainer>
      {tilesFailed && <p role="status" className="mt-2 text-body-sm">El mapa base no está disponible. Podés consultar las fichas en el listado.</p>}
    </>
  )
}
